'use strict';
const assert=require('node:assert/strict');
const {reading,codexRows,claudeRows,agyRows,resetTime}=require('./Usage.cjs');
const now=Date.now(), end=Math.floor(now/1000)+3600;
assert.equal(reading(70,0,now-901000),null);
assert.equal(reading(70,now-1),null);
assert.equal(reading(-1,0),null);
assert.equal(reading(101,0),null);
assert.equal(reading(0,0).left,0);
assert.equal(reading(100,0).left,100);
const codex=codexRows({rateLimits:{primary:{windowDurationMins:10080,usedPercent:9,resetsAt:end},secondary:{windowDurationMins:300,usedPercent:100,resetsAt:end}}});
assert.deepEqual(codex.map(x=>x.left),[0,91]);
assert.deepEqual(codexRows({rateLimits:{limitId:'other'}}),[]);
const claude=claudeRows('20% used Resets 9pm (Asia/Manila) Current week (all models) 45% used Resets Dec 23, 5pm (Asia/Manila)');
assert.deepEqual(claude.map(x=>x.left),[80,55]);
assert.equal(resetTime('1am',false,new Date(2026,11,31,23)),new Date(2027,0,1,1).getTime());
assert.equal(resetTime('Jan1,2am',true,new Date(2026,11,31,23)),new Date(2027,0,1,2).getTime());
const agy=agyRows({status:'SUCCESS',command:{data:{groups:[{buckets:[
 {window:'5h',remaining_fraction:.9},{window:'weekly',remaining_fraction:.67},
 {window:'5h',remaining_fraction:.4},{window:'weekly',remaining_fraction:.1,reset_time:new Date(now-1000).toISOString()}
]}]}}});
assert.deepEqual(agy.map(x=>x.left),[40,67]);
console.log('Usage parser checks passed.');
