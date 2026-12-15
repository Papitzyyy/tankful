'use strict';
// Only numeric quota data is returned. The account clients handle sign-in.
const fs=require('node:fs'), path=require('node:path'), cp=require('node:child_process');
const {stripVTControlCharacters}=require('node:util');
const home=process.env.USERPROFILE,local=process.env.LOCALAPPDATA;
function reading(left,reset,at=Date.now()){
 if(!Number.isFinite(left)||left<0||left>100||!Number.isFinite(at)||at>Date.now()+30000||at<Date.now()-900000)return null;
 if(reset!==0&&(!Number.isFinite(reset)||reset<=Date.now()))return null;
 return {left:Math.round(left),reset:Math.floor(reset/1000),at:Math.floor(at/1000)};
}
function used(value,reset,at){return Number.isFinite(value)&&reset>0?reading(100-value,reset*1000,at):null}
function codexRows(r){
 const q=r?.rateLimitsByLimitId?.codex??r?.rateLimits;
 if(!q||q.limitId&&q.limitId!=='codex')return [];
 return [300,10080].map(n=>{
  const w=[q.primary,q.secondary].find(x=>x?.windowDurationMins===n);
  return used(w?.usedPercent,w?.resetsAt);
 });
}
function account(){
 return new Promise(resolve=>{
  const exe=path.join(local,'Programs/OpenAI/Codex/bin/codex.exe');
  const proc=cp.spawn(exe,['app-server'],{windowsHide:true,stdio:['pipe','pipe','ignore'],cwd:__dirname});
  const io=require('node:readline').createInterface({input:proc.stdout});
  let done=false;
  function finish(rows=[]){
   if(done)return;done=true;clearTimeout(timer);io.close();proc.stdin.end();
   if(proc.pid&&proc.exitCode===null)proc.kill();resolve(rows);
  }
  const timer=setTimeout(()=>finish(),14000);
  proc.on('error',()=>finish());proc.on('exit',()=>finish());proc.stdin.on('error',()=>finish());
  const send=o=>proc.stdin.write(JSON.stringify(o)+'\n');
  io.on('line',line=>{
   try{
    const r=JSON.parse(line);
    if(r.id===1&&!r.error){send({method:'initialized'});send({method:'account/rateLimits/read',id:2,params:{}})}
    if(r.id===2)finish(codexRows(r.result));
   }catch{}
  });
  send({method:'initialize',id:1,params:{clientInfo:{name:'papimeterai',version:'2.0.0'}}});
 });
}
function sessions(root=path.join(process.env.CODEX_HOME||path.join(home,'.codex'),'sessions')){
 // Windows may leave mtime unchanged while Codex writes a session. Compare event timestamps.
 const rows=[null,null], files=[];
 for(let day=0;day<8;day++){
  const d=new Date();d.setDate(d.getDate()-day);
  const dir=path.join(root,String(d.getFullYear()),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0'));
  try{for(const file of fs.readdirSync(dir).filter(x=>x.endsWith('.jsonl')).sort().reverse().slice(0,16))files.push(path.join(dir,file))}catch{}
 }
 let budget=16*1024*1024;
 for(const file of files){
  if(budget<=0)break;
  let fd;
  try{
   fd=fs.openSync(file,'r');
   const size=fs.fstatSync(fd).size;
   const b=Buffer.alloc(Math.min(size,524288,budget));budget-=b.length;
   const len=fs.readSync(fd,b,0,b.length,size-b.length);
   for(const l of b.toString('utf8',0,len).split('\n').reverse()){
    if(!l.includes('"rate_limits"')||!l.includes('"token_count"'))continue;
    let e;try{e=JSON.parse(l)}catch{continue}
    const q=e.payload?.rate_limits,at=Date.parse(e.timestamp);
    if(e.payload?.type!=='token_count'||!q||q.limit_id&&q.limit_id!=='codex'||!Number.isFinite(at))continue;
    for(const w of [q.primary,q.secondary]){
     const i=w?.window_minutes===300?0:w?.window_minutes===10080?1:-1;
     if(i<0)continue;
     const v=used(w.used_percent,w.resets_at,at);
     if(v&&v.at>(rows[i]?.at??0))rows[i]=v;
    }
   }
  }catch{}finally{if(fd!==undefined)fs.closeSync(fd)}
 }
 return rows;
}
function agyRows(report){
 const rows=[null,null];if(report?.status!=='SUCCESS')return rows;
 for(const g of report.command.data.groups)for(const b of g.buckets||[]){
  const i=b.window==='5h'?0:b.window==='weekly'?1:-1;
  if(i<0||!Number.isFinite(b.remaining_fraction))continue;
  const v=reading(b.remaining_fraction*100,b.reset_time?Date.parse(b.reset_time):0);
  if(v&&(!rows[i]||v.left<rows[i].left||v.left===rows[i].left&&!rows[i].reset&&v.reset))rows[i]=v;
 }
 return rows;
}
function agy(){
 const b=cp.execFileSync(path.join(local,'agy/bin/agy.exe'),['usage','--json'],{cwd:__dirname,windowsHide:true,timeout:15000,stdio:['ignore','pipe','ignore'],env:{...process.env,AGY_CLI_DISABLE_AUTO_UPDATE:'true'}});
 return agyRows(JSON.parse(b));
}
function resetTime(s,weekly,now=new Date()){
 const m=/^(?:([A-Za-z]{3})(\d{1,2}),?)?(\d{1,2})(?::(\d\d))?(am|pm)/i.exec(s);
 if(!m||!!m[1]!==weekly)return 0;
 const r=new Date(now);
 if(weekly){
  const month='janfebmaraprmayjunjulaugsepoctnovdec'.indexOf(m[1].toLowerCase());
  if(month<0||month%3)return 0;
  r.setMonth(month/3,Number(m[2]));
 }
 r.setHours(Number(m[3])%12+(m[5].toLowerCase()==='pm'?12:0),Number(m[4]||0),0,0);
 if(r<=now){if(weekly)r.setFullYear(r.getFullYear()+1);else r.setDate(r.getDate()+1)}
 return r-now>(weekly?169:5.1)*3600000?0:r.getTime();
}
function claudeRows(data){
 const text=stripVTControlCharacters(data).replace(/[\s\u0000-\u001f]/g,'');
 const pair=/(\d{1,3})%usedResets([a-z\d,:]+)\([^)]*\)Currentweek\(allmodels\)[^\d%]{0,140}(\d{1,3})%usedResets([a-z\d,:]+)\(/i.exec(text);
 if(!pair)return [];
 return [reading(100-Number(pair[1]),resetTime(pair[2],false)),reading(100-Number(pair[3]),resetTime(pair[4],true))];
}
function claude(){
 // Use the local CLI's built-in usage view. No prompts, credential reads, or trust confirmations.
 const pty=require(path.join(local,'Programs/Antigravity IDE/resources/app/node_modules/node-pty'));
 const config=path.join(__dirname,'claude-workspace.txt');
 const cwd=process.env.PAPIMETER_CLAUDE_CWD||(fs.existsSync(config)?fs.readFileSync(config,'utf8').trim():home);
 if(!path.isAbsolute(cwd)||!fs.existsSync(cwd))return [];
 const args=['--strict-mcp-config','--setting-sources','user','--settings',JSON.stringify({disableAllHooks:true}),'--tools','','--','/usage'];
 return new Promise(resolve=>{
  const t=pty.spawn(path.join(home,'.local/bin/claude.exe'),args,{cwd,cols:126,rows:48,env:{...process.env,TERM:'xterm-256color',DISABLE_AUTOUPDATER:'1'}});
  let text='',done=false;
  function finish(rows=[]){if(done)return;done=true;clearTimeout(timer);try{t.kill()}catch{}resolve(rows)}
  const timer=setTimeout(()=>finish(),18000);
  t.onExit(()=>finish());
  t.onData(chunk=>{
   if(done)return;
   if(chunk.includes('\x1b[6n'))t.write('\x1b[1;1R');
   text=(text+chunk).slice(-90000);
   const rows=claudeRows(text);if(rows.every(Boolean)&&rows.length===2)finish(rows);
  });
 });
}
async function main(mode){
 let rows=[];
 try{
  if(mode==='claude')rows=await claude();
  if(mode==='agy')rows=agy();
  if(mode==='logs')rows=sessions();
  if(mode==='codex'){
   rows=await account();
   if(!rows[0]||!rows[1]){const fallback=sessions();rows=[rows[0]||fallback[0],rows[1]||fallback[1]]}
  }
 }catch{}
 const line=r=>r?[r.left,r.reset,r.at].join(' '):'-1 0 0';
 process.stdout.write(line(rows[0])+'\n'+line(rows[1])+'\n',()=>process.exit(0));
}
module.exports={reading,claudeRows,resetTime,agyRows,codexRows,sessions};
if(require.main===module)main(process.argv[2]);
