using System;
using System.Collections.Generic;
using Screen=System.Windows.Forms.Screen;
using System.IO;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using System.Globalization;

[assembly:System.Reflection.AssemblyTitle("Tankful")][assembly:System.Reflection.AssemblyProduct("Tankful")][assembly:System.Reflection.AssemblyVersion("2.9.8.0")]class PapimeterAI : Window {
 static string home=Path.GetDirectoryName(typeof(PapimeterAI).Assembly.Location);
#if SHOWCASE
 static readonly bool demo=true;
#else
 static readonly bool demo=false;
#endif
 static string pos=demo?Path.Combine(Path.GetTempPath(),"PapimeterDemoUnused"):Path.Combine(home,"position.txt");
 static string[] names={"Claude","Codex","Antigravity"};
 static string[] colors={"#FF883D","#FFFFFF","#F4F6FF"};
 static readonly Brush gravityBar=GravityBar();
 static readonly DrawingGroup gravityField=GravityField();
 static Brush GravityBar(){
 var bar=new LinearGradientBrush{StartPoint=P(0,0),EndPoint=P(1,0),Opacity=.91};
 var stops=bar.GradientStops;
 stops.Add(new GradientStop(C("#328AFF"),0));
 stops.Add(new GradientStop(C("#3B9FBE"),.14));
 stops.Add(new GradientStop(C("#69B680"),.27));
 stops.Add(new GradientStop(C("#CFB934"),.39));
 stops.Add(new GradientStop(C("#F69028"),.49));
 stops.Add(new GradientStop(C("#EE583F"),.61));
 stops.Add(new GradientStop(C("#C06278"),.73));
 stops.Add(new GradientStop(C("#777ED4"),.84));
 stops.Add(new GradientStop(C("#3787F5"),1));
 bar.Freeze();return bar;
 }
 static DrawingGroup GravityField(){
 // Anchor the warm crown and blue base to the whole ring, even at partial usage.
 var group=new DrawingGroup();
 var warm=new LinearGradientBrush{StartPoint=P(0,0),EndPoint=P(1,0)};
 warm.GradientStops.Add(new GradientStop(C("#49AAA5"),0));
 warm.GradientStops.Add(new GradientStop(C("#84BE65"),.17));
 warm.GradientStops.Add(new GradientStop(C("#E4B32C"),.35));
 warm.GradientStops.Add(new GradientStop(C("#FA8C2B"),.50));
 warm.GradientStops.Add(new GradientStop(C("#EE583F"),.68));
 warm.GradientStops.Add(new GradientStop(C("#C06278"),.89));
 warm.GradientStops.Add(new GradientStop(C("#9574B4"),1));
 var blue=new LinearGradientBrush{StartPoint=P(0,0),EndPoint=P(0,1)};
 blue.GradientStops.Add(new GradientStop(C("#003287F5"),.06));
 blue.GradientStops.Add(new GradientStop(C("#483287F5"),.32));
 blue.GradientStops.Add(new GradientStop(C("#EA3787F5"),.64));
 blue.GradientStops.Add(new GradientStop(C("#328AFF"),1));
 using(var g=group.Open()){
 var rect=new Rect(0,0,30,30);
 g.DrawRectangle(warm,null,rect);g.DrawRectangle(blue,null,rect);
 }
 group.Freeze();return group;
 }
 static Brush GravityRing(double x,double y){
 return new DrawingBrush(gravityField){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(x-15,y-15,30,30),Opacity=.94};
 }
 // Brushes, colors and text layouts are reused across frames. Parsing them every frame cost
 // most of the drawing time and fed the garbage collector, which caused stutters.
 static Dictionary<string,Brush> brushes;
 static Dictionary<string,Color> colorCache;
 static Brush B(string s){Brush b;if(brushes==null)brushes=new Dictionary<string,Brush>();if(!brushes.TryGetValue(s,out b)){b=(Brush)new BrushConverter().ConvertFromString(s);b.Freeze();brushes[s]=b;}return b;}
 static Color C(string s){Color c;if(colorCache==null)colorCache=new Dictionary<string,Color>();if(!colorCache.TryGetValue(s,out c))colorCache[s]=c=(Color)ColorConverter.ConvertFromString(s);return c;}
 static Point P(double x,double y){return new Point(x,y);}
 static double Clamp(double x,double a,double b){return Math.Max(a,Math.Min(b,x));}
 class Surface:FrameworkElement {
 public PapimeterAI owner;
 // Windows only sends clicks where the widget is drawn, so accept every one it sends.
 // (Without this, the left side strip ignored presses and could not be dragged.)
 protected override HitTestResult HitTestCore(PointHitTestParameters p){return new PointHitTestResult(this,p.HitPoint);}
 protected override void OnRender(DrawingContext g){long t0=PapimeterAI.Perf?Stopwatch.GetTimestamp():0;owner.Paint(g);if(PapimeterAI.Perf)PapimeterAI.RenderTicks+=Stopwatch.GetTimestamp()-t0;}
 }
 Surface canvas;
 int[] quota={-1,-1,-1,-1,-1,-1};
 int current=0,hot=-1;
 bool pinned,dragging,above,docked,attach,centered=true;
 double expand,velocity,goal,slide,scale=1,blend=1;
 int previous;
 bool still,full;
 int size=1;
 double custom=.64,dragX,dragScale,pulse;
 bool resizing,running;
 Stopwatch clock=new Stopwatch();
 double elapsed,lastFrame=-1;
 int paintCount;
 const double Medium=.80;
 double zoom=1;
 bool restoring,wasAbove;
 readonly MatrixTransform motion=new MatrixTransform();
 void UpdateMotion(){
 if(Side){motion.Matrix=System.Windows.Media.Matrix.Identity;return;}
 double z=1-(1-Medium)*Clamp(expand,0,1);
 if(!full){
 motion.Matrix=new Matrix(z,0,0,z,240*(1-z),(above?H+D:0)*(1-z));return;
 }
 double f=Math.Min(Width/W,Height/(H+D));
 double q=zoom*zoom*(3-2*zoom);
 double offsetX=(oldLeft+W*scale/2-Left-Width/2)/f;
 double offsetY=(oldTop-(wasAbove?D*scale:0)+(wasAbove?H+D:0)*scale*(1-z)-Top-(Height-(H+D)*f)/2)/f;
 double ratio=z*scale/f;
 motion.Matrix=new Matrix(q+(1-q)*ratio,0,0,q+(1-q)*ratio,(1-q)*(offsetX+240*(1-ratio)),(1-q)*offsetY);
 if(Background!=null&&!Background.IsFrozen)Background.Opacity=q;
 }
 MenuItem sizes;
 void Frame(object sender,EventArgs args){
 // Time each step by when the frame will be shown, so motion stays even at any refresh rate.
 var re=args as RenderingEventArgs;double now=re!=null?re.RenderingTime.TotalSeconds:clock.Elapsed.TotalSeconds;
 if(re!=null&&now==lastFrame)return;
 double dt=lastFrame<0?1/120.0:Math.Max(0,Math.Min(.05,now-lastFrame));lastFrame=now;elapsed=clock.Elapsed.TotalSeconds;
 PerfFrame(dt);
 if(spread!=paintGoal){
 spread=Clamp(spread+(paintGoal>spread?1:-1)*dt/.54,0,1);
 PaintBackdrop();canvas.InvalidateVisual();
 }
 if(full){
 zoom=Clamp(zoom+(restoring?-1:1)*dt/.36,0,1);
 if(restoring&&zoom<=0){FinishRestore();return;}
 }
 for(double t=dt;t>0;t-=.008){
 double h=Math.Min(t,.008);
 velocity+=((goal-expand)*335-28*velocity)*h;expand+=velocity*h;
 slide+=(Slot(current)-slide)*(1-Math.Exp(-17*h));
 }
 heightMix=Math.Min(1,heightMix+dt*5);blend=Math.Min(1,blend+dt*5.5);pulse=Math.Max(0,pulse-dt*2.1);
 if((!full||(!restoring&&zoom>=1))&&Math.Abs(velocity)+Math.Abs(goal-expand)<.005&&Math.Abs(Slot(current)-slide)<.003&&blend>=1&&spread==paintGoal&&heightMix>=1&&pulse<=0){
 expand=goal;velocity=0;slide=Slot(current);StopMotion();}
 UpdateMotion();
 if(!full||zoom==1||expand!=goal||blend<1||pulse>0)canvas.InvalidateVisual();
 }
 // Optional frame log for tuning smoothness: set TANKFUL_PERF=1, stats go to %TEMP%\tankful-perf.txt.
 internal static readonly bool Perf=Environment.GetEnvironmentVariable("TANKFUL_PERF")!=null;
 internal static long RenderTicks;static int perfFrames;static double perfWorst,perfStart;
 void PerfFrame(double dt){if(!Perf)return;if(perfFrames++==0)perfStart=clock.Elapsed.TotalSeconds;if(perfFrames>2&&dt>perfWorst)perfWorst=dt;}
 void PerfFlush(){if(!Perf||perfFrames<3)return;double span=clock.Elapsed.TotalSeconds-perfStart;
  try{File.AppendAllText(Path.Combine(Path.GetTempPath(),"tankful-perf.txt"),string.Format(CultureInfo.InvariantCulture,"frames={0} fps={1:0} worst={2:0.0}ms render={3:0.00}ms/frame\r\n",perfFrames,perfFrames/span,perfWorst*1000,RenderTicks*1000.0/Stopwatch.Frequency/perfFrames));}catch{}
  perfFrames=0;perfWorst=0;RenderTicks=0;}
 void StopMotion(){CompositionTarget.Rendering-=Frame;PerfFlush();running=false;clock.Stop();}
 void ResizeTo(double value){
 Top+=Y*scale;custom=Clamp(value,.52,1.45);size=3;Fit();
 foreach(MenuItem m in sizes.Items)m.IsChecked=false;
 }
 bool Grip(Point p){double edge=W-Inset;return !full&&!Side&&p.X>=edge-12&&p.X<=edge+2&&Math.Abs(p.Y-Y-H/2)<16;}
 double oldLeft,oldTop;
 MenuItem maximize;
 static ImageSource[] marks={Logo("claude.png"),Logo("PapiCodex.png"),Logo("antigravity.png")};
 static ImageSource Logo(string n){
 using(var s=typeof(PapimeterAI).Assembly.GetManifestResourceStream(n)){
 var image=System.Windows.Media.Imaging.BitmapFrame.Create(s,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
 image.Freeze();return image;}
 }
 DispatcherTimer leave=new DispatcherTimer(),refresh=new DispatcherTimer();
 const double W=480,H=46,D=280;
 DispatcherTimer sizeFeedback=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1050)};
 bool ShowSize {get{return !full&&(resizing||sizeFeedback.IsEnabled);}}
 void ShowStripSize(){sizeFeedback.Stop();sizeFeedback.Start();canvas.InvalidateVisual();}
 double Compact {get{return full?1:Math.Min(1,(.40+.68*Factor())/scale);}}
 double Spacing {get{return ShowSize?102*Compact:102*Compact+(106-102*Compact)*Clamp(expand,0,1);}}
 double Inset {get{return 18+(W/2-158*Compact-18)*(1-Clamp(expand,0,1));}}
 double Shorter {get{return meterStyle==3?89:58;}}
 bool Minimal {get{return !compare&&meterStyle>=2;}}
 double heightStart,heightMix=1;
 double Cut {get{double mix=heightMix*heightMix*(3-2*heightMix);return heightStart*(1-mix)+(Minimal?Shorter:0)*mix;}}
 double CardTop {get{return above?16+Cut:52;}}
 void TransitionHeight(double old){
 heightStart=old;
 heightMix=still||expand<.5||Math.Abs(old-(Minimal?Shorter:0))<.1?1:0;
 }
 double Y {get{return above?D:0;}}
 bool light,paintBase;
 double spread=1,paintGoal=1;
 Point origin;
 void PaintBackdrop(){
 if(!full)return;
 double t=spread*spread*(3-2*spread);
 if(paintBase)t=1-t;
 Color dark=C("#E3080809"),bright=C("#DDE2E5EC");
 Background=new SolidColorBrush(dark*(float)(1-t)+bright*(float)t);
 }
 int theme=2,glass=1;
 MenuItem appearance,tintMenu;
 static readonly Brush frost=Frost();
 static Brush Frost(){
 // A small repeating texture softens the glass without reading pixels from the desktop.
 const int n=96;
 var pixels=new byte[n*n*4];
 var random=new Random(17);
 for(int i=0;i<pixels.Length;i+=4){
 byte shade=(byte)(random.Next(2)*255);
 pixels[i]=pixels[i+1]=pixels[i+2]=shade;pixels[i+3]=(byte)random.Next(1,5);
 }
 var image=System.Windows.Media.Imaging.BitmapSource.Create(n,n,96,96,PixelFormats.Bgra32,null,pixels,n*4);
 image.Freeze();
 var tile=new ImageBrush(image){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,n,n)};
 tile.Freeze();return tile;
 }
 void ApplyGlass(int value,bool persist){
 glass=value;
 int i=0;foreach(MenuItem option in tintMenu.Items)option.IsChecked=i++==glass;
 canvas.InvalidateVisual();
 if(persist)Save();
 }
 static bool WindowsLight(){
 try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0))!=0;}catch{return false;}
 }
 void PreferencesChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs args){
 Dispatcher.BeginInvoke(new Action(delegate{if(!IsLoaded)return;if(!demo&&args.Category==Microsoft.Win32.UserPreferenceCategory.Desktop){backdrop=BlurredWallpaper();canvas.InvalidateVisual();}if(theme==2)ApplyTheme(2,false);}));
 }
 void ApplyTheme(int value,bool persist){
 bool oldLight=light;
 theme=value;
 light=value==0||(value==2&&WindowsLight());
 int i=0;foreach(MenuItem option in appearance.Items)option.IsChecked=i++==theme;
 if(light!=oldLight){
 if(IsLoaded&&!still){
 if(spread==paintGoal){
 paintBase=oldLight;spread=0;
 origin=expand>.5?P(355,CardTop+228-Cut):P(240,Y+22);
 }
 paintGoal=light==paintBase?0:1;
 Animate(goal);
 }else{paintBase=!light;spread=paintGoal=1;}
 PaintBackdrop();
 }
 canvas.InvalidateVisual();
 if(persist)Save();
 }
 void StyleMenu(ContextMenu menu){
 if(SystemParameters.HighContrast)return;
 var resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Parse(@"<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
 <ControlTemplate x:Key=""menuShell"" TargetType=""{x:Type ContextMenu}"">
  <Border Background=""{DynamicResource sheet}"" BorderBrush=""{DynamicResource border}"" BorderThickness=""1"" CornerRadius=""14"" Padding=""5"">
   <ScrollViewer VerticalScrollBarVisibility=""Auto"" HorizontalScrollBarVisibility=""Disabled"" CanContentScroll=""True"">
    <ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Cycle""/>
   </ScrollViewer>
  </Border>
 </ControlTemplate>
 <Style TargetType=""{x:Type MenuItem}"">
  <Setter Property=""Foreground"" Value=""{DynamicResource ink}""/>
  <Setter Property=""FontSize"" Value=""13""/>
  <Setter Property=""MinHeight"" Value=""28""/>
  <Setter Property=""Template"">
   <Setter.Value>
    <ControlTemplate TargetType=""{x:Type MenuItem}"">
     <Border x:Name=""row"" Background=""Transparent"" CornerRadius=""8"" Padding=""6,4"">
      <Grid>
       <Grid.ColumnDefinitions>
        <ColumnDefinition Width=""19""/>
        <ColumnDefinition Width=""*"" MinWidth=""85""/>
        <ColumnDefinition Width=""Auto"" MinWidth=""25""/>
       </Grid.ColumnDefinitions>
       <Path x:Name=""check"" Stroke=""{TemplateBinding Foreground}"" StrokeThickness=""1.6"" StrokeStartLineCap=""Round"" StrokeEndLineCap=""Round"" Data=""M1 6 L4 9 11 1"" VerticalAlignment=""Center"" Visibility=""Collapsed""/>
       <ContentPresenter Grid.Column=""1"" ContentSource=""Header"" RecognizesAccessKey=""True"" VerticalAlignment=""Center""/>
       <TextBlock Grid.Column=""2"" Margin=""4,0"" FontSize=""12"" Text=""{TemplateBinding InputGestureText}"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Opacity="".7""/>
       <Path Grid.Column=""2"" x:Name=""chevron"" Stroke=""{TemplateBinding Foreground}"" StrokeThickness=""1.4"" StrokeLineJoin=""Round"" Data=""M1 1 L5 5 1 9"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Visibility=""Collapsed""/>
       <Popup x:Name=""PART_Popup"" Placement=""Right"" HorizontalOffset=""5"" VerticalOffset=""-9"" AllowsTransparency=""True"" IsOpen=""{Binding IsSubmenuOpen,RelativeSource={RelativeSource TemplatedParent}}"">
        <Border Background=""{DynamicResource sheet}"" BorderBrush=""{DynamicResource border}"" BorderThickness=""1"" CornerRadius=""13"" Padding=""5"">
         <ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Cycle""/>
        </Border>
       </Popup>
      </Grid>
     </Border>
     <ControlTemplate.Triggers>
      <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""row"" Property=""Background"" Value=""{DynamicResource selected}""/></Trigger>
      <Trigger Property=""IsChecked"" Value=""True""><Setter TargetName=""check"" Property=""Visibility"" Value=""Visible""/></Trigger>
      <Trigger Property=""HasItems"" Value=""True""><Setter TargetName=""chevron"" Property=""Visibility"" Value=""Visible""/></Trigger>
     </ControlTemplate.Triggers>
    </ControlTemplate>
   </Setter.Value>
  </Setter>
 </Style>
</ResourceDictionary>");
 menu.Resources=resources;
 menu.Template=(ControlTemplate)resources["menuShell"];
 menu.Opened+=delegate{
 resources["sheet"]=B(light?"#F8F8FB":"#1D1E22");
 resources["ink"]=B(Ink);
 resources["border"]=B(light?"#C3C4C9":"#45464C");
 resources["selected"]=B(light?"#E1E4ED":"#393A40");
 };
 }
 void AddThemes(ContextMenu menu){
 appearance=new MenuItem{Header="Appearance"};
 foreach(string label in new[]{"Light","Dark","Follow Windows"}){
 int id=appearance.Items.Count;
 var option=new MenuItem{Header=label,IsCheckable=true};
 option.Click+=delegate{ApplyTheme(id,true);};appearance.Items.Add(option);
 }
 menu.Items.Add(appearance);
 tintMenu=new MenuItem{Header="Glass tint"};
 foreach(string label in new[]{"Soft","Balanced","Strong"}){
 int id=tintMenu.Items.Count;
 var option=new MenuItem{Header=label,IsCheckable=true};
 option.Click+=delegate{ApplyGlass(id,true);};tintMenu.Items.Add(option);
 }
 menu.Items.Add(tintMenu);
 ApplyGlass(glass,false);
 ApplyTheme(theme,false);
 }
 string Ink { get{return light?"#101116":"#FAFAFC";} }
 string Warning { get{return light?"#904111":"#FFCB92";} }
 string AccentText(int i){return light?(i==0?"#AE4206":"#252932"):colors[i];}
 Brush AccentBrush(int i){return i==2?gravityBar:B(light?(i==1?"#272A35":"#EA5D10"):colors[i]);}
 // Wallpaper is decoded once at low resolution. Blur only this layer, never the content.
 BitmapSource backdrop;
 static BitmapSource BlurredWallpaper(){
 try{
 string path=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","Wallpaper",null) as string;
 if(String.IsNullOrEmpty(path)||path.StartsWith(@"\\")||!File.Exists(path))
 path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Microsoft","Windows","Themes","TranscodedWallpaper");
 if(!File.Exists(path))return null;
 var input=new BitmapImage();
 using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
 input.BeginInit();input.CacheOption=BitmapCacheOption.OnLoad;input.DecodePixelWidth=256;input.StreamSource=stream;input.EndInit();
 }
 var source=new FormatConvertedBitmap(input,PixelFormats.Bgr32,null,0);
 int w=source.PixelWidth,h=source.PixelHeight;
 if(h<1||h>1024)return null;
 var a=new byte[w*h*4];var b=new byte[a.Length];
 source.CopyPixels(a,w*4,0);
 // Separable Gaussian, about 36 px standard deviation on a 1920px display.
 const int r=15;
 double[] kernel=new double[2*r+1];double sum=0;
 for(int i=-r;i<=r;i++){kernel[i+r]=Math.Exp(-i*i/50.0);sum+=kernel[i+r];}
 for(int i=0;i<kernel.Length;i++)kernel[i]/=sum;
 for(int pass=0;pass<2;pass++){
 for(int y=0;y<h;y++)for(int x=0;x<w;x++){
 double blue=0,green=0,red=0;
 for(int k=-r;k<=r;k++){
 int index=4*(pass==0?y*w+Math.Max(0,Math.Min(w-1,x+k)):Math.Max(0,Math.Min(h-1,y+k))*w+x);
 double f=kernel[k+r];blue+=f*a[index];green+=f*a[index+1];red+=f*a[index+2];
 }
 int j=4*(y*w+x);b[j]=(byte)Math.Round(blue);b[j+1]=(byte)Math.Round(green);b[j+2]=(byte)Math.Round(red);b[j+3]=255;
 }
 var tmp=a;a=b;b=tmp;
 }
 var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgr32,null,a,4*w);result.Freeze();return result;
 }catch{return null;}
 }
 // Glass brushes and shadow pens are built once per theme and frozen, so each frame only
 // references them instead of rebuilding and copying them to the render thread.
 Brush[] glassBrushes;string glassKey;
 static Pen[] shadowPens;static Transform[] shadowShifts;
 static LinearGradientBrush Grad(Point a,Point b,double opacity,params object[] stops){var r=new LinearGradientBrush{StartPoint=a,EndPoint=b,Opacity=opacity};for(int i=0;i<stops.Length;i+=2)r.GradientStops.Add(new GradientStop(C((string)stops[i]),(double)stops[i+1]));r.Freeze();return r;}
 Brush[] GlassBrushes(){
  string key=light+"/"+glass;if(glassBrushes!=null&&glassKey==key)return glassBrushes;glassKey=key;
  double op=light?(glass==0?.86:glass==1?.91:.97):(glass==0?.91:glass==1?.95:.98);
  var rim=Grad(P(.14,0),P(.86,1),1,light?"#FFFFFFFF":"#91FFFFFF",0.0,light?"#9BFFFFFF":"#46FFFFFF",.37,light?"#816C7592":"#26FFFFFF",.60,light?"#F1FFFFFF":"#65FFFFFF",1.0);
  return glassBrushes=new Brush[]{
   Grad(P(.05,0),P(.91,1),op,light?"#FFFFFF":"#191A20",0.0,light?"#E8EBF3":"#07080A",.42,light?"#F9F9FC":"#111217",1.0),
   Grad(P(0,0),P(.03,1),1,light?"#D9FFFFFF":"#23FFFFFF",0.0,light?"#43FFFFFF":"#07FFFFFF",.16,"#00FFFFFF",.52,light?"#46FFFFFF":"#0CFFFFFF",1.0),
   Grad(P(0,.1),P(1,.85),1,"#00FFFFFF",.07,light?"#72FFFFFF":"#08FFFFFF",.21,"#00FFFFFF",.44,"#00FFFFFF",.81,light?"#62FFFFFF":"#0DFFFFFF",1.0),
   rim};
 }
 Pen rimPen;Brush rimFor;
 void DrawGlass(DrawingContext g,Geometry shell){
 // A soft, rounded penumbra keeps the glass edge visible on bright and dark screens.
 if(shadowPens==null){shadowPens=new Pen[9];shadowShifts=new Transform[9];
  for(int n=1;n<=8;n++){var sb=B(n<=2?"#10030714":"#07030714");var pen=new Pen(sb,n*1.22){LineJoin=PenLineJoin.Round};pen.Freeze();shadowPens[n]=pen;var tt=new TranslateTransform(0,n*.48);tt.Freeze();shadowShifts[n]=tt;}}
 for(int n=1;n<=8;n++){g.PushTransform(shadowShifts[n]);g.DrawGeometry(shadowPens[n].Brush,shadowPens[n],shell);g.Pop();}
 g.PushClip(shell);
 // Fill the glass with blurred wallpaper; prevent sharp windows from bleeding through.
 g.DrawRectangle(B(light?"#D8DFF0":"#171820"),null,shell.Bounds);
 if(backdrop!=null){
 var area=CurrentScreen().Bounds;
 double dpi=PixelScale(),s=full?Math.Min(Width/W,Height/(H+D)):scale;
 double z=Math.Max(area.Width/(double)backdrop.PixelWidth,area.Height/(double)backdrop.PixelHeight)/dpi/s;
 double cx=(area.Left+area.Width/2.0)/dpi,cy=(area.Top+area.Height/2.0)/dpi;
 double width=backdrop.PixelWidth*z,height=backdrop.PixelHeight*z;
 g.DrawImage(backdrop,new Rect((cx-Left-Width*.5)/s+W*.5-width*.5,(cy-Top-Height*.5)/s+(H+D)*.5-height*.5,width,height));
 }
 var gb=GlassBrushes();
 g.DrawRectangle(gb[0],null,shell.Bounds);g.DrawRectangle(gb[1],null,shell.Bounds);g.DrawRectangle(gb[2],null,shell.Bounds);
 g.DrawRectangle(frost,null,shell.Bounds);
 g.Pop();
 if(rimFor!=gb[3]){rimPen=new Pen(gb[3],1);rimPen.Freeze();rimFor=gb[3];}
 g.DrawGeometry(null,rimPen,shell);
 }
 // Surface coordinates are stable during hover. The window is larger than the idle strip.
 static readonly string[] styleNames={"Smooth line","Segmented","Minimal","Slim lines"};
 int meterStyle;
 MenuItem meterMenu;
 void UpdateStyleMenu(){
 for(int i=0;i<meterMenu.Items.Count;i++)((MenuItem)meterMenu.Items[i]).IsChecked=i==meterStyle;
 }
 void ChooseStyle(int value){
 double old=Cut;
 meterStyle=value;compare=false;TransitionHeight(old);
 UpdateStyleMenu();Save();Animate(1);canvas.InvalidateVisual();
 }
 bool compare,exactTime,weekly,held;
 int over=-1,press=-1,scenario;
 Point down;
 MenuItem pin,used,week;
 string Hint(int id){
 switch(id){
 case 3:return pinned?"Unpin panel":"Keep panel open";
 case 4:return "More options";
 case 5:return "Show remaining";
 case 6:return "Show used";
 case 7:return demo?"Change sample":"Refresh now";
 case 8:return compare?"Provider details":"Compare providers";
 case 9:return "Minimize";
 case 10:return full?"Restore":"Maximize";
 case 11:return "Close panel";
 case 18:case 12:case 13:return exactTime?"Show countdown":"Show reset time";
 case 14:case 15:case 16:return "Open "+names[id-14];
 case 19:return "Display style · Next is "+styleNames[(meterStyle+1)%styleNames.Length]+" (D)";
 case 17:return light?"Use dark mode":"Use light mode";
 default:return "";
 }
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 int Hit(Point p){return Side?SideHit(p):HitBar(p);}
 static readonly bool tracing=Environment.GetEnvironmentVariable("TANKFUL_TRACE")!=null;
 static void Trace(string s){if(tracing)try{File.AppendAllText(Path.Combine(Path.GetTempPath(),"tankful-trace.txt"),DateTime.Now.ToString("ss.fff")+" "+s+"\r\n");}catch{}}
 int HitBar(Point p){
 double x=p.X,y=p.Y-Y;
 if(y>=0&&y<=H+3){
 if(expand>.75&&x<70)return 3;
 if(expand>.75&&x>410&&x<=445)return 4;
 int slot=(int)Clamp(Math.Floor((x-W/2)/Spacing+(shown.Count-1)/2.0+.5),0,shown.Count-1),i=shown[slot];
 if(Math.Abs(x-SlotX(slot))<=Spacing*.5)return i;
 }
 if(expand<.78)return -1;
 y=p.Y-CardTop;
 if(!compare&&y>=7&&y<=41&&x>=232&&x<270)return 19;
 if(y>=0&&y<=41&&x>=273&&x<=436)return x<369?5:6;
 if(Minimal&&meterStyle==3&&y>=42&&y<=110)return y<74?12:13;
 if(Minimal&&meterStyle==2&&y>=47&&y<=141)return y<90?12:13;
 if(!Minimal&&y>=55&&y<=202){
 if(compare){if(y<65)return -1;if(y>=168)return 18;int r=(int)Math.Floor((y-65)/34);return r<shown.Count?14+shown[r]:-1;}
 return x<W/2?12:13;
 }
 y+=Cut;
 if(y>=207&&y<=249){
 if(x<157)return 8;
 if(x>=303&&x<339)return 7;
 if(x>=339&&x<372)return 17;
 if(x>=372&&x<405)return 9;
 if(x>=405&&x<441)return 10;
 }
 if(y>=248&&y<269&&Math.Abs(x-W/2)<36)return 11;
 return -1;
 }
 void Pin(bool on){
 pinned=on;pin.IsChecked=pinned;
 if(on)Animate(1);else leave.Start();
 canvas.InvalidateVisual();
 }
 void Dismiss(){
 if(full)ToggleFull();
 tip.IsOpen=false;pinned=false;pin.IsChecked=false;compare=false;over=hot=-1;Animate(0);
 }
 void Compare(bool on){
 double old=Cut;compare=on;TransitionHeight(old);blend=1;Animate(1);canvas.InvalidateVisual();
 }
 readonly ToolTip tip=new ToolTip{StaysOpen=true,IsHitTestVisible=false,FontSize=13,Padding=new Thickness(10,5,10,5),Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,VerticalOffset=19};
 void UpdateHint(){
 tip.IsOpen=false;
 if(over<3||!IsVisible||held||dragging||resizing||canvas.ContextMenu.IsOpen||WindowState==WindowState.Minimized)return;
 string hint=Hint(over);
 if(hint.Length==0)return;
 tip.PlacementTarget=canvas;
 tip.Foreground=B(Ink);tip.Background=B(light?"#FFFFFF":"#202125");tip.BorderBrush=B(light?"#C7CAD2":"#55565D");
 tip.Content=hint;tip.IsOpen=true;
 }
 void Activate(int id){
 switch(id){
 case 0:case 1:case 2:
 if(compare){Compare(false);Hover(id);}else{Hover(id);Pin(!pinned);}break;
 case 3:Pin(!pinned);break;
 case 4:canvas.ContextMenu.PlacementTarget=canvas;canvas.ContextMenu.Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint;canvas.ContextMenu.IsOpen=true;break;
 case 5:case 6:showUsed=id==6;used.IsChecked=showUsed;Save();break;
 case 7:if(demo)scenario=(scenario+1)%3;Read();break;
 case 8:Compare(!compare);break;
 case 9:Minimize();break;
 case 10:ToggleFull(true);break;
 case 11:Dismiss();break;
 case 18:case 12:case 13:exactTime=!exactTime;Save();break;
 case 14:case 15:case 16:Compare(false);Hover(id-14);break;
 case 19:ChooseStyle((meterStyle+1)%styleNames.Length);break;
 case 17:ApplyTheme(light?1:0,true);break;
 }
 UpdateHint();canvas.InvalidateVisual();
 }
 void BindInput(){
 sizeFeedback.Tick+=delegate{sizeFeedback.Stop();canvas.InvalidateVisual();};
 leave.Interval=TimeSpan.FromMilliseconds(260);
 // Side strip: follow the real cursor, so the outermost pixels at the screen edge also switch apps.
 var edge=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
 edge.Tick+=delegate{
 if(!Side||dragging||resizing||held||canvas.ContextMenu.IsOpen||WindowState==WindowState.Minimized)return;
 var c=System.Windows.Forms.Control.MousePosition;Point p;
 try{p=canvas.PointFromScreen(new Point(c.X,c.Y));}catch{return;}
 bool column=p.X>=(side==1?-2:StripX-4)&&p.X<=(side==1?StripX+SW+4:SideWidth+2);
 if(!column||p.Y<4||p.Y>StripH){if(hot>=0&&!pinned&&!canvas.IsMouseOver&&!leave.IsEnabled&&!CursorInside())leave.Start();return;}
 int r=RowAt(p.Y);if(r<0||r>=shown.Count)return;
 int id=shown[r];
 if(hot!=id){leave.Stop();if(compare&&goal==0)Compare(false);if(!compare)Hover(id);}
 };
 edge.Start();
 // Stay in front: other always-on-top windows (taskbar, other apps) can cover it, so re-assert twice a second.
 var front=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
 front.Tick+=delegate{
 if(WindowState==WindowState.Minimized||canvas.ContextMenu.IsOpen||dragging||resizing||held)return;
 var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
 if(hwnd!=IntPtr.Zero)SetWindowPos(hwnd,new IntPtr(-1),0,0,0,0,0x0001|0x0002|0x0010|0x0200);
 };
 front.Start();
 Closed+=delegate{front.Stop();};
 Closed+=delegate{edge.Stop();};
 leave.Tick+=delegate{
 leave.Stop();if(full||pinned||dragging||resizing||held||canvas.IsMouseOver||canvas.ContextMenu.IsOpen)return;
 if(Side&&CursorInside()){leave.Start();return;}
 Trace("collapse");hot=-1;Animate(0);
 };
 canvas.MouseLeave+=delegate{Trace("leave");tip.IsOpen=false;over=-1;leave.Start();canvas.InvalidateVisual();};
 canvas.MouseMove+=delegate(object o,MouseEventArgs e){
 leave.Stop();if(dragging)return;
 var p=e.GetPosition(canvas);if(held)Trace("move "+Math.Round(p.X)+","+Math.Round(p.Y)+" btn="+e.LeftButton);
 if(resizing){
 double delta=(canvas.PointToScreen(p).X-dragX)/PixelScale();
 ResizeTo(dragScale+delta/(W-(centered?W/2:0)-Inset-9));return;
 }
 if(held&&e.LeftButton==MouseButtonState.Pressed&&!full&&(p-down).Length>5){
 held=false;press=-1;canvas.ReleaseMouseCapture();
 double x0=Left,y0=Top;
 dragging=true;Trace("drag start left="+Left+" top="+Top);
 // Close the panel at once so nothing animates while the window moves (no flicker).
 if(!pinned){StopMotion();hot=-1;goal=expand=velocity=0;slide=Slot(current);UpdateMotion();canvas.InvalidateVisual();}
 try{DragMove();}catch(InvalidOperationException){}finally{
 dragging=false;
 if(Math.Abs(Left-x0)+Math.Abs(Top-y0)>2)centered=false;
 Trace("drag end left="+Left+" top="+Top);DropSnap();Trace("after snap side="+side+" left="+Left+" top="+Top);
 Top+=Y*scale;Fit();Save();leave.Start();}
 return;
 }
 int id=Grip(p)?-1:Hit(p);
 canvas.Cursor=Grip(p)?Cursors.SizeWE:id>=0?Cursors.Hand:Cursors.Arrow;
 if(over!=id){over=id;UpdateHint();canvas.InvalidateVisual();}
 if(!held&&id>=0&&id<3){if(compare&&goal==0)Compare(false);if(!compare)Hover(id);}
 };
 canvas.MouseWheel+=delegate(object o,MouseWheelEventArgs e){
 if(!full){double center=Left+Width/2;ResizeTo(Factor()+.04*Math.Sign(e.Delta));ShowStripSize();if(!centered){Left=center-Width/2;Top+=Y*scale;Fit();}Save();e.Handled=true;}
 };
 canvas.MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){
 tip.IsOpen=false;var pt=e.GetPosition(canvas);
 if(Grip(pt)){dragScale=Factor();dragX=canvas.PointToScreen(pt).X;resizing=canvas.CaptureMouse();return;}
 down=pt;press=Hit(pt);held=canvas.CaptureMouse();e.Handled=true;Trace("down "+Math.Round(pt.X)+","+Math.Round(pt.Y)+" press="+press+" held="+held);
 };
 canvas.MouseLeftButtonUp+=delegate(object o,MouseButtonEventArgs e){
 if(resizing){canvas.ReleaseMouseCapture();return;}
 int id=press;bool click=held&&id>=0&&Hit(e.GetPosition(canvas))==id;
 held=false;press=-1;canvas.ReleaseMouseCapture();
 if(click)Activate(id);
 };
 canvas.LostMouseCapture+=delegate{Trace("lost capture held="+held);held=false;press=-1;if(resizing){resizing=false;ShowStripSize();Save();leave.Start();}};
 KeyDown+=delegate(object sender,KeyEventArgs e){
 if(canvas.ContextMenu.IsOpen)return;
 if(e.Key==Key.Escape){if(full)ToggleFull(true);else Dismiss();}
 else if(e.Key==Key.Left||e.Key==Key.Right){Compare(false);Hover(Step(e.Key==Key.Left?-1:1));}
 else if(e.Key==Key.C)Activate(8);
 else if(e.Key==Key.D)Activate(19);
 else if(e.Key==Key.R)Activate(7);
 else if(e.Key==Key.Space)Activate(3);
 else if(e.Key==Key.T)Activate(17);
 else return;e.Handled=true;
 };
 }
 void Sample(){
 int[][] samples={new[]{72,86,18,62,94,78},new[]{9,41,87,95,64,27},new[]{88,4,41,59,32,93}};
 long now=Now();
 int[] times={10440,324000,1380,122400,15120,578700};
 for(int i=0;i<6;i++){quota[i]=samples[scenario][i];seen[i]=now;reset[i]=now+times[i];}
 canvas.InvalidateVisual();
 }

 public PapimeterAI(){
 Title=demo?"Tankful · Sample data":"Tankful";Width=W;Height=H+D;Topmost=true;ShowActivated=false;ShowInTaskbar=false;
 WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=null;
 var r=SystemParameters.WorkArea;Left=r.Right-W-24;Top=r.Top+58;
 if(!demo){
 try{var a=File.ReadAllLines(pos);Left=double.Parse(a[0]);Top=double.Parse(a[1]);}catch{}
 try{var a=File.ReadAllLines(pos);size=(int)Clamp(int.Parse(a[2]),0,3);still=bool.Parse(a[3]);if(a.Length>4)custom=Clamp(double.Parse(a[4],CultureInfo.InvariantCulture),.52,1.45);if(a.Length>5)showUsed=bool.Parse(a[5]);if(a.Length>6)centered=bool.Parse(a[6]);if(a.Length>7)theme=(int)Clamp(int.Parse(a[7]),0,2);if(a.Length>8)glass=(int)Clamp(int.Parse(a[8]),0,2);if(a.Length>9)exactTime=bool.Parse(a[9]);if(a.Length>10)weekly=bool.Parse(a[10]);if(a.Length>11)attach=bool.Parse(a[11]);else if(!centered)Left=Math.Round(Left+W*(Math.Max(.93,Factor())-Math.Max(1,Factor()))/2);if(a.Length>12)meterStyle=(int)Clamp(int.Parse(a[12]),0,3);if(a.Length>13){int m=int.Parse(a[13]);for(int n=0;n<3;n++)hiddenApps[n]=(m>>n&1)==1;}if(a.Length>14)side=(int)Clamp(int.Parse(a[14]),0,2);if(a.Length>15)sideIcons=bool.Parse(a[15]);}catch{}
 }else{centered=false;size=3;custom=1.22;theme=1;expand=goal=1;current=hot=1;slide=1;pinned=true;compare=true;
 Left=r.Left+(r.Width-W*custom)/2;Top=r.Top+(r.Height-(H+D)*custom)/2;ShowInTaskbar=true;}
 backdrop=demo?null:BlurredWallpaper();
 LocationChanged+=delegate{if(canvas!=null)canvas.InvalidateVisual();};
 canvas=new Surface{owner=this,Width=W,Height=H+D};
 canvas.RenderTransform=this.motion;UpdateMotion();
 Content=new Viewbox{Child=canvas,Stretch=Stretch.Uniform};
 Fit();
 StateChanged+=delegate{if(WindowState==WindowState.Normal)ShowInTaskbar=demo;};
 RenderOptions.SetBitmapScalingMode(canvas,BitmapScalingMode.HighQuality);
 TextOptions.SetTextRenderingMode(canvas,TextRenderingMode.Grayscale);
 TextOptions.SetTextHintingMode(canvas,TextHintingMode.Fixed);
 Closed+=delegate{leave.Stop();refresh.Stop();sizeFeedback.Stop();Microsoft.Win32.SystemEvents.UserPreferenceChanged-=PreferencesChanged;StopMotion();};
 BindInput();
 var menu=new ContextMenu{FontFamily=new FontFamily("Segoe UI"),FontSize=13,Padding=new Thickness(5),HasDropShadow=true};StyleMenu(menu);AddThemes(menu);
 Closed+=delegate{tip.IsOpen=false;};
 menu.Opened+=delegate{tip.IsOpen=false;};
 var displays=new MenuItem{Header="Move to monitor"};menu.Items.Add(displays);
 menu.Opened+=delegate{
 displays.Items.Clear();
 foreach(var screen in Screen.AllScreens){
 var dest=screen;
 var label=screen.DeviceName.Substring(screen.DeviceName.LastIndexOf('Y')+1);
 var item=new MenuItem{Header="Display "+label+(screen.Primary?" (primary)":" (secondary)"),IsChecked=CurrentScreen().DeviceName==dest.DeviceName};
 item.Click+=delegate{MoveTo(dest);};displays.Items.Add(item);
 }
 };
 meterMenu=new MenuItem{Header="Display style"};
 foreach(string label in styleNames){
 int choice=meterMenu.Items.Count;
 var item=new MenuItem{Header=label,IsCheckable=true};
 item.Click+=delegate{ChooseStyle(choice);};meterMenu.Items.Add(item);
 }
 UpdateStyleMenu();
 notchMode=new MenuItem{Header="Attach as notch at top",IsCheckable=true,IsChecked=attach};
 notchMode.Click+=delegate{attach=notchMode.IsChecked;if(side!=0){side=0;UpdateSideMenu();}if(full)ToggleFull();if(attach)CenterAtTop();else{Top+=Y*scale;Fit();Save();}};
 menu.Items.Add(notchMode);
 var center=new MenuItem{Header="Center at top"};
 center.Click+=delegate{CenterAtTop();};menu.Items.Add(center);
 var position=new MenuItem{Header="Position"};
 string[] places={"Top of screen","Left side","Right side"};
 for(int n=0;n<3;n++){int place=n;sideItems[n]=new MenuItem{Header=places[n],IsCheckable=true,IsChecked=side==n};sideItems[n].Click+=delegate{SetSide(place);};position.Items.Add(sideItems[n]);}
 position.Items.Add(new Separator());
 var iconsOnly=new MenuItem{Header="Side: icons only",IsCheckable=true,IsChecked=sideIcons};
 iconsOnly.Click+=delegate{sideIcons=iconsOnly.IsChecked;if(Side){Top+=Y*scale;Fit();}canvas.InvalidateVisual();Save();};
 position.Items.Add(iconsOnly);
 var mini=new MenuItem{Header="Minimize"};mini.Click+=delegate{Minimize();};menu.Items.Add(mini);
 maximize=new MenuItem{Header="Maximize"};maximize.Click+=delegate{ToggleFull(true);};menu.Items.Add(maximize);
 sizes=new MenuItem{Header="Size"};menu.Items.Add(sizes);
 foreach(string label in new[]{"Small","Medium","Large"}){
 int index=sizes.Items.Count;
 var item=new MenuItem{Header=label,IsChecked=index==size};
 item.Click+=delegate{foreach(MenuItem m in sizes.Items)m.IsChecked=false;item.IsChecked=true;Choose(index);};
 sizes.Items.Add(item);}
 var motion=new MenuItem{Header="Reduce motion",IsCheckable=true,IsChecked=still};
 motion.Click+=delegate{still=motion.IsChecked;Animate(goal);Save();};menu.Items.Add(motion);
 pin=new MenuItem{Header="Keep details open",InputGestureText="Space",IsCheckable=true,IsChecked=pinned};
 pin.Click+=delegate{Pin(pin.IsChecked);};
 menu.Items.Add(pin);
 used=new MenuItem{Header="Show used percentages",IsCheckable=true,IsChecked=showUsed};
 used.Click+=delegate{showUsed=used.IsChecked;Save();canvas.InvalidateVisual();};menu.Items.Add(used);
 week=new MenuItem{Header="Show weekly rings",IsCheckable=true,IsChecked=weekly};
 week.Click+=delegate{weekly=week.IsChecked;Save();canvas.InvalidateVisual();};menu.Items.Add(week);
 var apps=new MenuItem{Header="Show apps"};
 apps.SubmenuOpened+=delegate{
 apps.Items.Clear();
 for(int n=0;n<3;n++){
 int app=n;
 var item=new MenuItem{Header=names[n]+(present[n]||demo?"":" (not installed)"),IsCheckable=true,IsChecked=!hiddenApps[n],IsEnabled=present[n]||demo,StaysOpenOnClick=true};
 item.Click+=delegate{hiddenApps[app]=!item.IsChecked;UpdateShown();item.IsChecked=shown.Contains(app);hiddenApps[app]=!item.IsChecked;Save();};
 apps.Items.Add(item);
 }
 };
 apps.Items.Add(new MenuItem{Header="…"});
 var all=new MenuItem{Header="Compare all providers",InputGestureText="C"};all.Click+=delegate{Compare(true);Pin(true);};menu.Items.Insert(0,all);
 var reload=new MenuItem{Header=demo?"Change sample":"Refresh usage",InputGestureText="R"};reload.Click+=delegate{Activate(7);};menu.Items.Add(reload);
 var quit=new MenuItem{Header="Quit Tankful"};quit.Click+=delegate{Close();};
 menu.Items.Clear();
 foreach(var section in new[]{new[]{all,pin,used,week,apps,reload},new[]{meterMenu,appearance,tintMenu,sizes,motion},new[]{position,displays,center,notchMode},new[]{mini,maximize,quit}}){
 if(menu.Items.Count>0){
 var divider=new Separator{Height=1,Margin=new Thickness(10,4,10,4)};
 var line=new FrameworkElementFactory(typeof(Border));line.SetResourceReference(Border.BackgroundProperty,"border");
 if(!SystemParameters.HighContrast)divider.Template=new ControlTemplate(typeof(Separator)){VisualTree=line};
 menu.Items.Add(divider);
 }
 foreach(var entry in section)menu.Items.Add(entry);
 }
 menu.Closed+=delegate{leave.Start();};canvas.ContextMenu=menu;
 refresh.Interval=TimeSpan.FromSeconds(15);refresh.Tick+=delegate{Read(false);};refresh.Start();
 Loaded+=delegate{Microsoft.Win32.SystemEvents.UserPreferenceChanged+=PreferencesChanged;canvas.InvalidateVisual();Read();Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplayChanged;};
 Closed+=delegate{Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplayChanged;};
 }
 double PixelScale(){return VisualTreeHelper.GetDpi(this).DpiScaleX;}
 Rect Area(Screen screen){
 double d=PixelScale();var b=screen.WorkingArea;
 return new Rect(b.Left/d,b.Top/d,b.Width/d,b.Height/d);
 }
 Screen CurrentScreen(){
 double d=PixelScale();
 if(Side)return Screen.FromPoint(new System.Drawing.Point((int)((Left+(StripX+SW/2)*scale)*d),(int)((Top+StripH*scale/2)*d)));
 return Screen.FromPoint(new System.Drawing.Point((int)((Left+Width/2)*d),(int)((Top+(full?Height/2:H*scale/2))*d)));
 }
 void MoveTo(Screen target){
 bool restoreFull=full;if(full)ToggleFull();
 Top+=Y*scale;
 var from=Area(CurrentScreen());var to=Area(target);
 Left=to.Left+(Left-from.Left)*to.Width/from.Width;
 Top=to.Top+(Top-from.Top)*to.Height/from.Height;
 Fit();Save();if(restoreFull)ToggleFull();
 }
 void DisplayChanged(object sender,EventArgs args){
 Dispatcher.BeginInvoke(new Action(delegate{
 if(!IsLoaded||dragging||resizing)return;
 if(full){var r=Area(CurrentScreen());Left=r.Left;Top=r.Top;Width=r.Width;Height=r.Height;}
 else{Top+=Y*scale;Fit();}
 }));
 }
 void CenterAtTop(){if(side!=0){side=0;UpdateSideMenu();}
 if(full)ToggleFull();
 centered=true;Top+=Y*scale;Fit();Save();
 }
 void Minimize(){ShowInTaskbar=true;WindowState=WindowState.Minimized;}
 void FinishRestore(){
 StopMotion();full=false;restoring=false;maximize.Header="Maximize";
 Background=null;Left=oldLeft;Top=oldTop;Fit();UpdateMotion();hot=-1;
 Animate(pinned?1:0);
 }
 void ToggleFull(bool smooth=false){
 tip.IsOpen=false;
 if(full){
 if(!smooth||still){FinishRestore();return;}
 restoring=!restoring;Animate(1);return;
 }
 var r=Area(CurrentScreen());
 oldLeft=Left;oldTop=Top+Y*scale;wasAbove=above;
 full=true;above=false;canvas.Width=W;maximize.Header="Restore";
 Left=r.Left;Top=r.Top;Width=r.Width;Height=r.Height;
 Background=B(light?"#DDE2E5EC":"#E3080809").Clone();
 zoom=smooth&&!still?0:1;UpdateMotion();Animate(1);canvas.InvalidateVisual();
 }
 void Choose(int index){
 if(full)ToggleFull();
 Left+=Width/2;Top+=Y*scale;size=index;Left-=W*Math.Max(1,Factor())/2;Fit();ShowStripSize();Save();
 }
 double Factor(){return new[]{.64,.82,1.05,custom}[size];}
 void Save(){if(demo)return;try{File.WriteAllLines(pos,new[]{(full?oldLeft:Left).ToString(),(full?oldTop:Top+Y*scale).ToString(),size.ToString(),still.ToString(),custom.ToString(CultureInfo.InvariantCulture),showUsed.ToString(),centered.ToString(),theme.ToString(),glass.ToString(),exactTime.ToString(),weekly.ToString(),attach.ToString(),meterStyle.ToString(),((hiddenApps[0]?1:0)|(hiddenApps[1]?2:0)|(hiddenApps[2]?4:0)).ToString(),side.ToString(),sideIcons.ToString()});}catch{}}
 void Hover(int i){if(!shown.Contains(i))return;if(hot!=i){if(hot<0){slide=Slot(i);if(expand<.01&&!pinned)compare=false;}previous=current;blend=expand>.9&&previous!=i&&!still?0:1;pulse=still?0:1;hot=current=i;Animate(1);}}
 void Fit(){
 if(Side){FitSide();return;}
 if(canvas!=null)canvas.Width=W;
 scale=Math.Max(1,Factor());Width=W*scale;Height=(H+D)*scale;
 var r=Area(CurrentScreen());
 if(centered){Left=Math.Round(r.Left+(r.Width-Width)/2);Top=r.Top;}
 Left=Clamp(Left,r.Left,r.Right-Width);Top=Clamp(Top,r.Top,r.Bottom-H*scale);
 docked=attach&&Top-r.Top<=14;
 if(docked)Top=r.Top;
 else if(Top-r.Top<6)Top=r.Top+6;
 above=Top+Height>r.Bottom;Top-=Y*scale;UpdateMotion();canvas.InvalidateVisual();
 }
 void Animate(double v){goal=v;if(still&&full){zoom=1;restoring=false;}if(!still){if(!running){elapsed=0;lastFrame=-1;clock.Restart();running=true;CompositionTarget.Rendering+=Frame;}}else{StopMotion();spread=paintGoal;PaintBackdrop();heightMix=blend=1;pulse=0;expand=v;slide=Slot(current);velocity=0;UpdateMotion();canvas.InvalidateVisual();}}
 static long Now(){return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}
 long[] reset=new long[6],seen=new long[6],due=new long[3];
 bool[] busy=new bool[3],failed=new bool[3];
 int[] periods={180,90,120};
 string[] plans=new string[3];
 bool showUsed;
 // Apps only appear when they are installed. "Show apps" in the menu can hide more.
 bool[] present={true,true,true},hiddenApps=new bool[3];
 List<int> shown=new List<int>{0,1,2};
 bool NoneInstalled{get{return !demo&&!present[0]&&!present[1]&&!present[2];}}
 void UpdateShown(){
 if(!demo)for(int n=0;n<3;n++)present[n]=Readers.Installed(n);
 var next=new List<int>();
 for(int n=0;n<3;n++)if((present[n]||NoneInstalled)&&!hiddenApps[n])next.Add(n);
 if(next.Count==0)for(int n=0;n<3;n++)if(present[n]||NoneInstalled){next.Add(n);break;}
 if(System.Linq.Enumerable.SequenceEqual(next,shown))return;
 shown=next;
 if(!shown.Contains(current)){current=shown[0];if(hot>=0)hot=current;previous=current;}
 slide=Slot(current);
 canvas.InvalidateVisual();
 }
 int Slot(int i){int s=shown.IndexOf(i);return s<0?0:s;}
 double SlotX(double slot){return 240+(slot-(shown.Count-1)/2.0)*Spacing;}
 int Step(int dir){int s=Slot(current)+dir;return shown[(s%shown.Count+shown.Count)%shown.Count];}
 long Age(int i){return Math.Max(0,Now()-seen[i]);}
 int Value(int i){
 if(quota[i]<0||Age(i)>=900||(reset[i]>0&&reset[i]<=Now()))return -1;
 return showUsed?100-quota[i]:quota[i];
 }
 bool Old(int i){return Age(i)>=300||failed[i/2];}
 string Countdown(int i){
 if(Value(i)<0)return busy[i/2]?"Checking…":NoneInstalled?"Install Claude Code, Codex or Antigravity":failed[i/2]?"Open "+names[i/2]+" and sign in once":"Unavailable";
 if(reset[i]==0)return "No reset given";
 int minutes=(int)Math.Ceiling((reset[i]-Now())/60.0);
 return "Resets in "+TimeLeft(Math.Min(i%2==0?300:10080,Math.Max(1,minutes)));
 }
 void Read(bool force=true){
 if(demo){if(force||Age(0)>=840)Sample();canvas.InvalidateVisual();return;}
 UpdateShown();
 long now=Now();
 for(int n=0;n<3;n++){
 if(busy[n]||!present[n])continue;
 int k=2*n;
 bool expired=(reset[k]>0&&reset[k]<=now)||(reset[k+1]>0&&reset[k+1]<=now);
 bool live=force||now>=due[n]||(expired&&now>=due[n]-periods[n]+30);
 if(!live&&n!=1)continue;
 if(live)due[n]=now+periods[n];
 Fetch(n,live);
 }
 canvas.InvalidateVisual();
 }
 // Readers.cs asks each AI app directly: no Node.js or other app needed.
 void Fetch(int n,bool live){
 if(demo)return;
 busy[n]=true;
 ThreadPool.QueueUserWorkItem(delegate{
 long[,] data=new long[2,3];
 for(int i=0;i<2;i++)data[i,0]=-1;
 string plan=null;
 try{
 var r=Readers.Read(n,live);plan=r.Plan;
 for(int i=0;i<2;i++)if(r.Rows[i]!=null){data[i,0]=r.Rows[i].Left;data[i,1]=r.Rows[i].Reset;data[i,2]=r.Rows[i].At;}
 }catch{}
 Dispatcher.BeginInvoke(new Action(delegate{
 if(live&&plan!=null)plans[n]=plan;
 busy[n]=false;
 int ok=0;
 for(int i=0;i<2;i++){
 int k=2*n+i;
 long value=data[i,0],end=data[i,1],stamp=data[i,2];
 if(value<0||value>100||stamp<=0||stamp>Now()+30||stamp<Now()-900||(end!=0&&end<=Now()))continue;
 ok++;
 if(stamp<seen[k]||(!live&&stamp==seen[k]))continue;
 // A locally logged percentage can lag the server in the same window.
 if(!live&&end==reset[k]&&value>quota[k]&&Age(k)<300)continue;
 quota[k]=(int)value;reset[k]=end;seen[k]=stamp;
 }
 if(live){failed[n]=ok==0;if(ok==0)due[n]=Now()+60;}
 else if(ok==2&&Age(n*2)<120)failed[n]=false;
 canvas.InvalidateVisual();
 }));
 });
 }
 string TimeLeft(int m){return m>=1440?m/1440+"d "+m%1440/60+"h":m>=60?m/60+"h "+m%60+"m":m+"m";}
 string Percent(int k){int v=Value(k);return v<0?"—":v+"%";}
 void Mark(DrawingContext g,int i,double x,double y,double size,bool animated){
 double p=animated&&hot==i?pulse:0;
 double phase=(1-p)*Math.PI;
 double lift=Math.Sin(phase)*p;
 double d=size*(i==1?1.2:1)*(1+.13*lift);
 y-=2.5*lift;
 g.PushTransform(new RotateTransform(13*Math.Sin(phase*4)*p,x,y));
 if(i==2){
 g.DrawImage(marks[i],new Rect(x-d/2,y-d/2,d,d));g.Pop();return;
 }
 if(i==1){
 if(light)g.DrawEllipse(B("#22242B"),null,P(x,y),d*.53,d*.53);
 g.DrawImage(marks[i],new Rect(x-d/2,y-d/2,d,d));g.Pop();return;
 }
 var mask=new ImageBrush(marks[i]){Stretch=Stretch.Uniform};
 g.PushOpacityMask(mask);
 g.DrawRectangle(B(light&&i==0?"#EF6316":colors[i]),null,new Rect(x-d/2,y-d/2,d,d));
 g.Pop();g.Pop();
 }
 void Ring(DrawingContext g,int i,double x,double y,bool label=true){
 var center=P(x,y);
 const double radius=14;
 g.DrawEllipse(B(light?"#CCFFFFFF":"#D0050506"),null,center,radius,radius);
 int index=i*2+(weekly?1:0);var value=Value(index);
 double f=value/100.0;
 var pen=new Pen(i==2?GravityRing(x,y):AccentBrush(i),2.45){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
 g.DrawEllipse(null,new Pen(B(light?"#352A3344":"#38FFFFFF"),2.35),center,radius,radius);
 if(f>=1)g.DrawEllipse(null,pen,center,radius,radius);
 else if(f>0){
 double a=f*Math.PI*2;
 var arc=new StreamGeometry();
 using(var c=arc.Open()){
 c.BeginFigure(P(x,y-radius),false,false);
 c.ArcTo(P(x+radius*Math.Sin(a),y-radius*Math.Cos(a)),new Size(radius,radius),0,f>.5,SweepDirection.Clockwise,true,false);
 }
 g.DrawGeometry(null,pen,arc);
 }
 Mark(g,i,x,y,17.5,true);
 string ink=value<0?Sub:Old(index)?Warning:Ink;
 if(label)Label(g,Percent(index),x+22,y-.65,17.5,ink,400);
 }
 Geometry Shell(double top,double bottom,double pad,bool notch){
 double l=pad,r=W-pad,b=bottom,t=top,k=notch?16:0;
 if(!notch&&b-t<=45)return new RectangleGeometry(new Rect(l,t,r-l,b-t),(b-t)/2,(b-t)/2);
 var outline=new StreamGeometry();
 using(var path=outline.Open()){
 if(notch){
 path.BeginFigure(P(l-k,t),true,true);
 path.LineTo(P(r+k,t),true,false);
 path.BezierTo(P(r+5,t),P(r,t+5),P(r,t+k),true,false);
 }else{
 path.BeginFigure(P(l,t+20),true,true);
 path.BezierTo(P(l,t+7),P(l+7,t),P(l+20,t),true,false);
 path.LineTo(P(r-20,t),true,false);
 path.BezierTo(P(r-7,t),P(r,t+7),P(r,t+20),true,false);
 }
 path.LineTo(P(r,b-21),true,false);
 path.BezierTo(P(r,b-7),P(r-7,b),P(r-21,b),true,false);
 path.LineTo(P(l+21,b),true,false);
 path.BezierTo(P(l+7,b),P(l,b-7),P(l,b-21),true,false);
 if(notch){
 path.LineTo(P(l,t+k),true,false);
 path.BezierTo(P(l,t+5),P(l+5,t),P(l-k,t),true,false);
 }
 }
 outline.Freeze();return outline;
 }
 string Sub {get{return light?"#474B58":"#CACBD4";}}
 string Hair {get{return light?"#242D3444":"#28FFFFFF";}}
 string Lift {get{return light?"#B8FFFFFF":"#1BFFFFFF";}}
 string Track {get{return light?"#24232B38":"#33FFFFFF";}}
 string Alive {get{return light?"#0D8151":"#78DEAB";}}
 static readonly FontFamily family=new FontFamily("Segoe UI Variable Text, Segoe UI");
 static readonly Dictionary<int,Typeface> faces=new Dictionary<int,Typeface>();
 readonly Dictionary<string,FormattedText> texts=new Dictionary<string,FormattedText>();
 static Typeface Font(int weight){Typeface f;if(!faces.TryGetValue(weight,out f))faces[weight]=f=new Typeface(family,FontStyles.Normal,FontWeight.FromOpenTypeWeight(weight),FontStretches.Normal);return f;}
 double dipCache;int dipFrame=-1;
 double Dip(){if(dipFrame!=paintCount){dipCache=VisualTreeHelper.GetDpi(canvas).PixelsPerDip;dipFrame=paintCount;}return dipCache;}
 double Label(DrawingContext g,string s,double x,double cy,double size,string color,int weight=400,int align=0){
 var font=Font(weight);double dip=Dip();string key=s+"\u0001"+size+"\u0001"+color+"\u0001"+weight+"\u0001"+dip;
 FormattedText text;if(!texts.TryGetValue(key,out text)){if(texts.Count>800)texts.Clear();
 texts[key]=text=new FormattedText(s,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,size,B(color),dip);}
 g.DrawText(text,P(x-text.Width*align/2,cy-text.Height/2));
 return text.Width;
 }
 void Rule(DrawingContext g,double x,double y,double x2,double y2,string c){
 g.DrawLine(new Pen(B(c),1),P(x,y),P(x2,y2));
 }
 // Draw symbols as vectors so the icons remain sharp on scaled monitors.
 void Glyph(DrawingContext g,string key,double cx,double cy,string color,double size=18){
 string path=null;
 switch(key){
 case "style":path="M2,4 H18 M2,10 H18 M2,16 H18 M7,2 V6 M14,8 V12 M6,14 V18";break;
 case "clock":path="M10,2 A8,8 0 1 1 9.99,2 M10,5 L10,10 13,12";break;
 case "compare":path="M3,17 L3,10 M9,17 L9,3 M15,17 L15,7";break;
 case "back":path="M17,10 H3 M9,4 L3,10 9,16";break;
 case "refresh":path="M17,8 A7,7 0 1 0 16,14 M17,3 L17,8 12,8";break;
 case "sun":path="M10,6 A4,4 0 1 1 9.99,6 M10,1 V3 M10,17 V19 M1,10 H3 M17,10 H19 M4,4 L5,5 M15,15 L16,16 M4,16 L5,15 M15,5 L16,4";break;
 case "moon":path="M16.5,13 A7.4,7.4 0 0 1 7,3 A7.5,7.5 0 1 0 16.5,13 Z";break;
 case "pin":path="M10,2 L18,10 M11,3 L6,8 3,8 12,17 12,14 17,9 M7.5,12.5 L2.5,17.5";break;
 case "min":path="M4,10 H16";break;
 case "max":path=full?"M3,8 H8 V3 M17,12 H12 V17":"M3,9 V3 H9 M11,17 H17 V11";break;
 case "more":for(int i=-1;i<2;i++)g.DrawEllipse(B(color),null,P(cx+5*i,cy),1.55,1.55);return;
 case "forward":path="M7,5 L12,10 7,15";break;
 }
 if(path==null)return;
 g.PushTransform(new TranslateTransform(cx-size/2,cy-size/2));g.PushTransform(new ScaleTransform(size/20,size/20));
 var pen=new Pen(B(color),key=="compare"?2.45:1.65){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
 g.DrawGeometry(null,pen,Geometry.Parse(path));g.Pop();g.Pop();
 }
 void Button(DrawingContext g,int id,string icon,double x,double y,bool active=false){
 if(over==id||active)g.DrawRoundedRectangle(B(Lift),null,new Rect(x-15,y-15,30,30),10,10);
 Glyph(g,icon,x,y,active||over==id?Ink:Sub,icon=="pin"?17:18);
 }
 string RemainingTime(int k){
 if(Value(k)<0)return busy[k/2]?"Checking…":"Unavailable";
 if(reset[k]==0)return "Reset unknown";
 var dt=DateTimeOffset.FromUnixTimeSeconds(reset[k]).ToLocalTime();
 if(exactTime)return dt.ToString(k%2==0?"h:mm tt":"ddd, h:mm tt",CultureInfo.InvariantCulture);
 return Countdown(k).Replace("Resets in ","");
 }
 string Freshness(int i){
 if(demo)return "Sample data";
 int k=i*2;bool first=Value(k)>=0,second=Value(k+1)>=0;
 if(!first&&!second)return busy[i]?"Checking limits…":"No reading";
 if(!first||!second)return "Partial reading";
 long age=Math.Max(Age(k),Age(k+1));
 if(failed[i]||age>=300)return age<60?"Refresh failed":"Stale · "+age/60+"m ago";
 return age<60?"Updated just now":"Updated "+age/60+"m ago";
 }
 static readonly Geometry segments=MakeSegments();
 static Geometry MakeSegments(){
 var ticks=new GeometryGroup();
 for(int n=0;n<36;n++){
 double h=n%9==0||n==35?24:18;
 ticks.Children.Add(new RectangleGeometry(new Rect(n*5.05,-h/2,3.15,h),1.55,1.55));
 }
 ticks.Freeze();return ticks;
 }
 void SmallRing(DrawingContext g,int k,double x,double y){
 int v=Value(k);
 var center=P(x,y);
 const double r=10;
 g.DrawEllipse(null,new Pen(B(Track),2.5),center,r,r);
 if(v<=0)return;
 var pen=new Pen(k/2==2?GravityRing(x,y):AccentBrush(k/2),2.5){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
 if(v==100){g.DrawEllipse(null,pen,center,r,r);return;}
 double angle=2*Math.PI*v/100;
 var arc=new StreamGeometry();
 using(var path=arc.Open()){
 path.BeginFigure(P(x,y-r),false,false);
 path.ArcTo(P(x+r*Math.Sin(angle),y-r*Math.Cos(angle)),new Size(r,r),0,v>50,SweepDirection.Clockwise,true,false);
 }
 g.DrawGeometry(null,pen,arc);
 }
 string ResetLabel(int k){
 return (Value(k)>=0&&reset[k]>0?(exactTime?"Resets ":"Resets in "):"")+RemainingTime(k);
 }
 void MinimalDetail(DrawingContext g,int i,double top){
 for(int j=0;j<2;j++){
 int k=2*i+j;
 double y=top+68+43*j;
 if(over==12+j)g.DrawRoundedRectangle(B(Lift),null,new Rect(37,y-19,406,38),12,12);
 SmallRing(g,k,58,y);
 Label(g,j==0?"5 hours":"Weekly",80,y-1,15,Ink,500);
 Label(g,ResetLabel(k),171,y-1,14,over==12+j?Ink:Sub);
 Label(g,Percent(k),433,y-1,21,Value(k)<0?Sub:Old(k)?Warning:Ink,400,2);
 }
 }
 void Meter(DrawingContext g,int i,double x,double top){
 int v=Value(i);
 double y=top+140;
 if(meterStyle==1){
 g.PushTransform(new TranslateTransform(x,y));
 g.DrawGeometry(B(Track),null,segments);
 if(v>0){
 g.PushClip(new RectangleGeometry(new Rect(0,-13,180*v/100.0,26)));
 g.DrawGeometry(AccentBrush(i/2),null,segments);
 g.Pop();
 }
 g.Pop();return;
 }
 var track=new Rect(x,y-4,180,8);
 g.DrawRoundedRectangle(B(Track),null,track,4,4);
 if(v<=0)return;
 // The fill is clipped to the exact quota, including a one-percent sliver.
 g.PushClip(new RectangleGeometry(track,4,4));
 double end=180*v/100.0;
 var fill=new Rect(x,y-4,end,8);
 g.DrawRoundedRectangle(AccentBrush(i/2),null,fill,Math.Min(4,end*.5),4);
 g.Pop();
 }
 void Detail(DrawingContext g,int i,double top){
 Mark(g,i,58,top+24,21,false);
 double nameWidth=Label(g,names[i],78,top+23,19,Ink,600);
 if(plans[i]!=null)Label(g,plans[i],78+nameWidth+8,top+24,13.5,Sub,500);
 if(meterStyle==3){
 for(int j=0;j<2;j++){
 int k=i*2+j,v=Value(k);
 double y=top+58+j*31;
 Label(g,j==0?"5 hours":"Weekly",46,y,14,Ink,500);
 var rail=new Rect(109,y-2,105,4);
 g.DrawRoundedRectangle(B(Track),null,rail,2,2);
 if(v>0)g.DrawRoundedRectangle(AccentBrush(i),null,new Rect(109,y-2,1.05*v,4),2,2);
 Label(g,Percent(k),266,y,15,v<0?Sub:Old(k)?Warning:Ink,400,2);
 Label(g,ResetLabel(k),434,y,13,over==12+j?Ink:Sub,400,2);
 }
 return;
 }
 if(Minimal){MinimalDetail(g,i,top);return;}
 Rule(g,240,top+60,240,top+182,Hair);
 for(int j=0;j<2;j++){
 int k=2*i+j;double x=45+j*210;
 Label(g,j==0?"5-hour window":"Weekly limit",x,top+65,15,Sub,500);
 int value=Value(k);
 string num=value<0?"—":value.ToString();
 double width=Label(g,num,x-2,top+101,46,Ink,400);
 if(value>=0)Label(g,"%",x+width+2,top+108,25,Sub);
 Meter(g,k,x,top);
 Glyph(g,"clock",x+7,top+173,over==12+j?Ink:Sub,16);
 Label(g,ResetLabel(k),x+21,top+172,14,over==12+j?Ink:Sub,400);
 }
 }
 int NextReset(){
 int next=-1;
 for(int i=0;i<6;i++){
 if(!shown.Contains(i/2)||Value(i)<0||Old(i)||reset[i]<=Now())continue;
 if(next<0||reset[i]<reset[next])next=i;
 }
 return next;
 }
 void Matrix(DrawingContext g,double top){
 Label(g,"All providers",45,top+23,19,Ink,600);
 Label(g,"Provider",46,top+51,13.5,Sub,500);
 Label(g,"5 hours",205,top+51,13.5,Sub,500);
 Label(g,"Weekly",329,top+51,13.5,Sub,500);
 foreach(int i in shown){
 double y=top+82+34*Slot(i);
 if(over==14+i)g.DrawRoundedRectangle(B(Lift),null,new Rect(34,y-16,412,32),11,11);
 Mark(g,i,55,y,18,false);Label(g,names[i],74,y,15,Ink,500);
 for(int j=0;j<2;j++){
 int k=i*2+j;double x=205+j*124;int v=Value(k);
 g.DrawRoundedRectangle(B(Track),null,new Rect(x,y-2.5,59,5),2.5,2.5);
 if(v>0)g.DrawRoundedRectangle(AccentBrush(i),null,new Rect(x,y-2.5,59*v/100.0,5),2.5,2.5);
 Label(g,Percent(k),x+105,y-1,15,v<0?Sub:Old(k)?Warning:Ink,400,2);
 }
 }
 Rule(g,45,top+168,435,top+168,Hair);
 int next=NextReset();
 string line=next<0?"Waiting for a reset time":names[next/2]+(next%2==0?" · 5-hour limit":" · Weekly limit")+(exactTime?" · ":" in ")+RemainingTime(next);
 Glyph(g,"clock",53,top+183,Sub,14);
 Label(g,"Next reset",67,top+182,13,Sub,500);
 Label(g,line,434,top+182,13,over==18?Ink:Sub,400,2);
 }
 void Footer(DrawingContext g,double top){
 double y=top+228;
 
 g.DrawRoundedRectangle(B(over==8?(light?"#FFFFFFFF":"#31FFFFFF"):Lift),new Pen(B(Hair),.85),new Rect(40,y-16,112,32),16,16);
 Glyph(g,compare?"back":"compare",60,y,Ink,15);
 Label(g,compare?"Details":"Compare",76,y-1,14,Ink,500);
 bool stale=Old(current*2)||Old(current*2+1)||Value(current*2)<0||Value(current*2+1)<0;
 string msg=Freshness(current);
 if(compare&&!demo){
 int bad=0;for(int n=0;n<6;n++)if(shown.Contains(n/2)&&(Value(n)<0||Old(n)))bad++;
 stale=bad>0;msg=stale?"Check readings":"All up to date";
 }
 if(ShowSize&&!demo){
 msg="Strip  "+Math.Round(316*Compact*scale)+" × "+Math.Round((docked||above?42:36)*scale);
 }else g.DrawEllipse(B(demo?Warning:stale?Warning:Alive),null,P(168,y),3,3);
 Label(g,msg,178,y-.5,13,Sub,400);
 Button(g,7,"refresh",321,y);
 Button(g,17,light?"moon":"sun",355,y);
 Button(g,9,"min",388,y);Button(g,10,"max",421,y);
 g.DrawRoundedRectangle(B(over==11?Ink:Track),null,new Rect(218,top+252,44,3.5),1.75,1.75);
 }
 StreamGeometry Wash(double radius){
 var shape=new StreamGeometry();
 using(var path=shape.Open()){
 for(int n=0;n<144;n++){
 double angle=n*Math.PI/72;
 double r=radius*(1+.065*Math.Sin(3*angle+spread*5)+.046*Math.Sin(5*angle-spread*6)+.021*Math.Cos(9*angle+spread*7));
 Point p=P(origin.X+r*Math.Cos(angle),origin.Y+r*Math.Sin(angle));
 if(n==0)path.BeginFigure(p,true,true);else path.LineTo(p,true,true);
 }
 }
 shape.Freeze();return shape;
 }
 void Paint(DrawingContext g){paintCount++;
 if(spread==paintGoal||Side){PaintLayer(g);return;}
 bool target=light;
 try{
 light=paintBase;PaintLayer(g);
 double t=spread*spread*(3-2*spread);
 double far=Math.Sqrt(Math.Pow(Math.Max(origin.X-Inset,W-Inset-origin.X),2)+Math.Pow(Math.Max(origin.Y,H+D-origin.Y)*Clamp(expand,0,1)+30,2));
 double radius=far*1.22*(.28*spread+.72*t);
 var mask=Wash(radius);
 var edge=Shell(Y-(above?(270-Cut)*expand:0)+4,Y+H+(above?0:(270-Cut)*expand)-6*(1-Clamp(expand,0,1)),Inset,false);
 g.PushClip(edge);
 g.DrawGeometry(null,new Pen(B(paintBase?"#290E1022":"#35FFFFFF"),11),mask);
 g.DrawGeometry(null,new Pen(B("#75FFFFFF"),2),mask);
 g.Pop();
 light=!paintBase;
 g.PushClip(mask);PaintLayer(g);g.Pop();
 }finally{light=target;}
 }
 void PaintLayer(DrawingContext g){
 if(Side){PaintSide(g);return;}
 double a=Clamp(expand,0,1);
 double ext=(270-Cut)*Math.Max(0,expand);
 double trim=(docked&&!full&&!above?4:6)*(1-a);
 bool notch=docked&&!full&&!above;
 double topPad=notch?0:4;
 var shell=Shell(Y-(above?ext:0)+topPad,Y+H+(above?0:ext)-(above?0:trim),Inset,notch);
 DrawGlass(g,shell);
 g.PushClip(shell);
 double y=Y+H/2+(above?-1:1)*3*a+(1-a)*(notch?-2:above?2:-1);
 double sp=Spacing;
 double s=ShowSize?Compact:Compact+(1-Compact)*a;
 if(a>.001){
 g.PushOpacity(a);
 if(ShowSize)g.DrawRoundedRectangle(B(Lift),new Pen(B(Hair),.85),new Rect(240-158*s,y-20,316*s,40),20,20);
 else if(!compare)g.DrawRoundedRectangle(B(Lift),new Pen(B(Hair),.8),new Rect(SlotX(slide)-49,y-18,98,36),18,18);
 Button(g,3,"pin",51,y,pinned);
 Button(g,4,"more",428,y);
 g.Pop();
 }
 foreach(int i in shown){double center=SlotX(Slot(i));
 g.PushTransform(new ScaleTransform(s,s,center,y));
 Ring(g,i,center-22,y);
 g.Pop();
 }
 if(!full&&a>.1){
 g.PushOpacity(a);g.DrawRoundedRectangle(B(Track),null,new Rect(W-Inset-8,y-6,2,12),1,1);g.Pop();
 }
 if(a>.01)PaintCard(g,a);
 g.Pop();
 }
 void PaintCard(DrawingContext g,double a){
 double top=CardTop;
 g.PushOpacity(a*a);
 g.PushTransform(new TranslateTransform(0,(above?1:-1)*(1-a)*10));
 var card=new Rect(29,top,422,199-Cut);
 var fill=new LinearGradientBrush(C(light?"#EAFFFFFF":"#EF202125"),C(light?"#BFFFFFFF":"#F0121215"),84);
 g.DrawRoundedRectangle(fill,new Pen(B(light?"#F2FFFFFF":"#19FFFFFF"),1),card,19,19);
 if(!compare){
 var glow=new RadialGradientBrush(C(AccentText(current)),C(AccentText(current))){Opacity=light?.045:.075,Center=P(0,0),GradientOrigin=P(0,0),RadiusX=.8,RadiusY=1};
 glow.GradientStops[1].Color=Color.FromArgb(0,glow.GradientStops[1].Color.R,glow.GradientStops[1].Color.G,glow.GradientStops[1].Color.B);
 g.DrawRoundedRectangle(glow,null,card,19,19);
 }
 g.PushClip(new RectangleGeometry(card,19,19));
 if(compare)Matrix(g,top);
 else{
 double mix=still?1:blend*blend*(3-2*blend);
 // Use a shallow slide to avoid double-imaging the numbers while switching.
 if(mix<1)g.PushTransform(new TranslateTransform((current>previous?1:-1)*9*(1-mix),0));
 g.PushOpacity(.65+.35*mix);Detail(g,current,top);g.Pop();
 if(mix<1)g.Pop();
 }
 g.Pop();
 if(!compare)Button(g,19,"style",251,top+24);
 g.DrawRoundedRectangle(B(light?"#12000000":"#7A09090C"),null,new Rect(277,top+9,158,30),15,15);
 g.DrawRoundedRectangle(B(light?"#FFFFFFFF":"#3D3D42"),new Pen(B(Hair),.7),new Rect(showUsed?369:279,top+11,showUsed?64:90,26),13,13);
 Label(g,"Remaining",324,top+23,13,showUsed?Sub:Ink,500,1);
 Label(g,"Used",401,top+23,13,showUsed?Ink:Sub,500,1);
 Footer(g,top-Cut);
 g.Pop();g.Pop();
 }
 // ---------- Side layout: a vertical strip on the left or right edge, details slide out beside it ----------
 int side; // 0 = top bar, 1 = left side, 2 = right side
 bool Side{get{return side!=0&&!full;}}
 const double SG=10;
 bool sideIcons;
 // K: the strip uses the same visual size as the collapsed top bar.
 double K{get{return Compact;}}
 double SW{get{return (sideIcons?54:100)*K;}}
 // EP: a 6 px margin between the strip and the screen edge that still catches the mouse,
 // so sliding along the very edge keeps switching apps.
 const double EP=6;
 double SideWidth{get{return W+SG+SW+EP;}}
 double StripX{get{return side==1?EP:W+SG;}}
 double PanelX{get{return side==1?EP+SW+SG:0;}}
 double PanelZoom{get{return 1-(1-Medium)*Clamp(expand,0,1);}}
 double RowY(double slot){return 4+(26+slot*42)*K;}
 int RowAt(double y){return (int)Math.Floor((y-4-5*K)/(42*K));}
 double StripH{get{return 4+(10+42*shown.Count)*K;}}
 void PaintSide(DrawingContext g){
 double a=Clamp(expand,0,1);
 if(a>.01){
 double dir=side==1?-1:1;
 g.PushOpacity(a);
 // Same size as the top layout: the open panel is drawn at 80%, anchored beside the strip.
 double z=PanelZoom,ax=side==1?0:W;
 g.PushTransform(new MatrixTransform(z,0,0,z,(1-z)*ax+PanelX+dir*(1-a)*16,0));
 double ext=(270-Cut)*a;
 var panel=Shell(4,H+ext,18,false);
 DrawGlass(g,panel);g.PushClip(panel);
 double y=H/2+2;
 Button(g,3,"pin",51,y,pinned);
 Button(g,4,"more",428,y);
 Label(g,compare?"All providers":names[current],240,y,14,Sub,600,1);
 PaintCard(g,a);
 g.Pop();g.Pop();g.Pop();
 }
 double sx=StripX;
 g.DrawRectangle(B("#01000000"),null,new Rect(side==1?0:sx+SW-20,4,EP+20,StripH-4));
 if(a>.3)g.DrawRectangle(B("#01000000"),null,new Rect(side==1?sx+SW-10:W-28,4,SG+48,H+(270-Cut)*a));
 var strip=new RectangleGeometry(new Rect(sx,4,SW,StripH-4),22*K,22*K);
 DrawGlass(g,strip);
 g.PushClip(strip);
 if(a>.001&&!compare){
 g.PushOpacity(a);
 double ry=RowY(slide);
 g.DrawRoundedRectangle(B(Lift),new Pen(B(Hair),.8),new Rect(sx+6*K,ry-18*K,SW-12*K,36*K),18*K,18*K);
 g.Pop();
 }
 foreach(int i in shown){double rx=sideIcons?sx+SW/2:sx+26*K,ry=RowY(Slot(i));g.PushTransform(new ScaleTransform(K,K,rx,ry));Ring(g,i,rx,ry,!sideIcons);g.Pop();}
 g.Pop();
 }
 // Hit test in side mode: rings in the strip, everything else in the panel (same ids as the top bar).
 int SideHit(Point p){
 double sx=StripX;
 if(p.X>=(side==1?0:sx)&&p.X<=(side==1?sx+SW:sx+SW+EP)&&p.Y>=4&&p.Y<=StripH){
 int r=RowAt(p.Y);
 return r>=0&&r<shown.Count?shown[r]:-1;
 }
 if(expand<.78)return -1;
 double z=PanelZoom,ax=side==1?0:W;
 var q=new Point((p.X-PanelX-(1-z)*ax)/z,p.Y/z);
 if(q.X<0||q.X>W)return -1;
 if(q.Y>=0&&q.Y<=H+3){if(q.X<70)return 3;if(q.X>410&&q.X<=445)return 4;return -1;}
 return HitBar(q);
 }
 // Windows can report the mouse as gone while the layered window repaints; check the real cursor.
 bool CursorInside(){
 var c=System.Windows.Forms.Control.MousePosition;
 Point p;try{p=canvas.PointFromScreen(new Point(c.X,c.Y));}catch(Exception e){Trace("inside error "+e.Message);return false;}
 if(p.X>=(side==1?-2:StripX-4)&&p.X<=(side==1?StripX+SW+4:SideWidth+2)&&p.Y>=0&&p.Y<=StripH+4)return true;
 if(expand<.3)return false;
 double lo=Math.Min(StripX+SW,PanelX),hi=Math.Max(StripX,PanelX+W);
 return p.X>=lo&&p.X<=hi&&p.Y>=0&&p.Y<=H+(270-Cut)*Clamp(expand,0,1)+6;
 }
 void FitSide(){
 above=false;docked=false;if(canvas!=null)canvas.Width=SideWidth;
 scale=Math.Max(1,Factor());Width=SideWidth*scale;Height=(H+D)*scale;
 var r=Area(CurrentScreen());
 Left=side==1?r.Left:r.Right-Width;
 Top=Clamp(Top,r.Top+6,r.Bottom-StripH*scale-6);
 UpdateMotion();canvas.InvalidateVisual();
 }
 // After a drag, snap to whichever edge is closer.
 MenuItem notchMode;
 // Drag and drop picks the layout: drop near the top edge for the notch, near the left or right
 // edge for the side strip, anywhere else for a floating bar.
 void DropSnap(){
 var c=System.Windows.Forms.Control.MousePosition;double d=PixelScale(),x=c.X/d,y=c.Y/d;
 var r=Area(Screen.FromPoint(c));const double near=48;
 if(y-r.Top<=near){
 if(side!=0){side=0;UpdateSideMenu();}
 attach=true;if(notchMode!=null)notchMode.IsChecked=true;
 // Stay where it was dropped along the top edge (left, middle or right).
 if(full)ToggleFull();
 centered=false;if(canvas!=null)canvas.Width=W;
 scale=Math.Max(1,Factor());Left=x-W*scale/2;Top=r.Top;return;
 }
 // A side strip being moved up or down: judge by where the strip lands, not the mouse,
 // so grabbing it anywhere keeps it on the edge.
 bool wasSide=Side;double ex=wasSide?Left+(StripX+SW/2)*scale:x,en=wasSide?SW*scale/2+48:near;
 if(ex-r.Left<=en||r.Right-ex<=en){
 int s=ex-r.Left<=en?1:2;bool keep=wasSide&&s==side;
 if(side!=s){side=s;centered=false;attach=false;if(notchMode!=null)notchMode.IsChecked=false;UpdateSideMenu();}
 if(canvas!=null)canvas.Width=SideWidth;
 if(!keep)Top=y-StripH*scale/2;
 // Pin the strip to the screen it was dropped on (a monitor next to this edge must not take it).
 Left=side==1?r.Left:r.Right-SideWidth*scale;return;
 }
 if(side!=0){side=0;UpdateSideMenu();attach=false;centered=false;if(notchMode!=null)notchMode.IsChecked=false;Left=x-W*scale/2;Top=y-H*scale/2;}
 }
 void SnapSide(){
 if(!Side)return;
 double cx=Left+(StripX+SW/2)*scale;
 var r=Area(CurrentScreen());
 side=cx<r.Left+r.Width/2?1:2;
 }
 void SetSide(int value){
 if(full)ToggleFull();
 side=value;
 if(side!=0){centered=false;attach=false;var r=Area(CurrentScreen());Top=r.Top+Math.Round(r.Height*.12);}
 else{Top=Area(CurrentScreen()).Top+6;centered=true;}
 Top+=Y*scale;Fit();Save();UpdateSideMenu();
 }
 MenuItem[] sideItems=new MenuItem[3];
 void UpdateSideMenu(){for(int n=0;n<3;n++)if(sideItems[n]!=null)sideItems[n].IsChecked=side==n;}
 [STAThread]public static void Main(){System.Runtime.GCSettings.LatencyMode=System.Runtime.GCLatencyMode.SustainedLowLatency;bool fresh;using(var mutex=new Mutex(true,demo?"PapimeterShowcase":"PapimeterAISingleInstance",out fresh)){if(fresh)new Application().Run(new PapimeterAI());}}
}
