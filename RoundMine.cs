using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Text.RegularExpressions;

using System.Runtime.InteropServices;
class Solver {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PT pt);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,int n);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out PT p);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr info);
 struct PT {public int X,Y;}
 struct Box {public int L,T,R,B;}
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Box rect);
 static IntPtr hwnd;
 static Box box;
 static void Stable(){
 Guard();Box b;Check(GetWindowRect(hwnd,out b)&&b.Equals(box),"窗口位置改变，已停止。");
 }
 static int[] Batch(int[] v,bool risk,int[] original=null){
 if(!v.All(x=>x==-1)){
 var d=Solve(v);
 var safe=all.Where(i=>d[i]==-3&&(original==null||original[i]==-1)).OrderByDescending(i=>near[i].Count(j=>d[j]==-1)).Take(20).ToArray();
 if(safe.Length>0)return safe;
 }
 int pick=Choose(v,risk);
 return pick<0?new int[0]:new[]{pick};
 }
 static int W,H;
 static int[] all;
 static int[][] near;
 static PT[] points;
 static void Init(int w,int h){
 W=w;H=h;all=Enumerable.Range(0,w*h).ToArray();
 near=all.Select(i=>all.Where(j=>i!=j && Math.Abs(i%w-j%w)<=1 && Math.Abs(i/w-j/w)<=1).ToArray()).ToArray();
 }
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
 delegate bool Visitor(IntPtr h,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visitor cb,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h,Visitor cb,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
 [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder s,int cap);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder s,int cap);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,System.Text.StringBuilder s,uint flags,uint ms,out IntPtr result);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
 [DllImport("user32.dll")] static extern void keybd_event(byte vk,byte scan,uint flags,UIntPtr extra);
 static uint gamePid;
 static bool autoMode;
 static string Title(IntPtr h){
 var b=new System.Text.StringBuilder(256);GetWindowText(h,b,b.Capacity);return b.ToString().Trim();
 }
 static bool Owned(IntPtr h){
 uint pid;GetWindowThreadProcessId(h,out pid);
 return h!=IntPtr.Zero&&h!=hwnd&&pid==gamePid&&(GetAncestor(h,3)==GetAncestor(hwnd,3)||Title(h)=="游戏失败"||Title(h)=="游戏胜利"||Title(h)=="游戏获胜");
 }
 static string ChildText(IntPtr h){
 var b=new System.Text.StringBuilder(256);IntPtr count;
 SendMessageTimeout(h,13,new IntPtr(b.Capacity),b,2,100,out count);
 return b.ToString();
 }
 enum Outcome {Other,Lost,Won}
 static Outcome Identify(string title,string body){
 if(title.Contains("胜利")||title.Contains("获胜")||title.Contains("胜出")||title.Contains("成功")||body.Contains("您赢了")||body.Contains("你赢了"))return Outcome.Won;
 if(title=="游戏失败"||body.Contains("您输了")||body.Contains("你输了"))return Outcome.Lost;
 return Outcome.Other;
 }
 static bool Again(string s){var label=s.Replace("&","").Replace(" ","");return label.StartsWith("再玩一局")||label.StartsWith("再玩一次")||label.StartsWith("新游戏");}
 class EndRound:Exception{
 public IntPtr dialog,button;public Outcome outcome;
 public EndRound(IntPtr h,IntPtr b,Outcome o){dialog=h;button=b;outcome=o;}
 }
 static EndRound Result(IntPtr h){
 if(!Owned(h)||!IsWindowVisible(h))return null;
 string title=Title(h),body="";IntPtr button=IntPtr.Zero;
 EnumChildWindows(h,(child,unused)=>{
 if(!IsWindowVisible(child))return true;
 var cls=new System.Text.StringBuilder(100);GetClassName(child,cls,100);
 string name=cls.ToString().ToLowerInvariant();
 if(!name.Contains("button")&&!name.Contains("static")&&!name.Contains("link"))return true;
 string text=ChildText(child);body+=" "+text;
 if(name.Contains("button")&&Again(text)&&IsWindowEnabled(child))button=child;
 return true;
 },IntPtr.Zero);
 var result=Identify(title,body);
 return result==Outcome.Other?null:new EndRound(h,button,result);
 }
 static void EscapeCheck(){Check((GetAsyncKeyState(27)&0x8001)==0,"已按 Esc 停止。");}
 static void Guard(){
 EscapeCheck();var fg=GetForegroundWindow();
 if(fg==hwnd&&IsWindowEnabled(hwnd))return;
 if(autoMode){
 if(fg==hwnd)fg=GetLastActivePopup(hwnd);
 var e=Result(fg);if(e!=null)throw e;
 }
 throw new Exception("扫雷失去焦点或弹出其他窗口，已停止。");
 }
 static bool ContinueAfter(Outcome o){return o==Outcome.Lost;}
 static void NextRound(EndRound end){
 for(int tick=0;tick<30;tick++){EscapeCheck();Thread.Sleep(100);if(tick>=2&&GetForegroundWindow()==end.dialog&&IsWindowEnabled(end.dialog))break; if(GetForegroundWindow()!=IntPtr.Zero&&!SameGame(GetForegroundWindow()))throw new Exception("已切换窗口，停止连续挑战。");}EscapeCheck();
 var again=Result(end.dialog);
 Check(again!=null&&again.outcome==end.outcome&&again.outcome!=Outcome.Other&&GetForegroundWindow()==end.dialog,"结算窗口已变化，未操作。");
 EscapeCheck();
 if(again.button!=IntPtr.Zero){
 Check(PostMessage(again.button,0xF5,IntPtr.Zero,IntPtr.Zero),"无法启动下一局。");
 }else{
 Check((Title(end.dialog)=="游戏失败"||again.outcome==Outcome.Won)&&GetForegroundWindow()==end.dialog,"未找到再玩一局按钮。");
 // Windows 7 Chinese Minesweeper: 再玩一局(P).
 keybd_event(0x12,0,0,UIntPtr.Zero);
 try{keybd_event(0x50,0,0,UIntPtr.Zero);keybd_event(0x50,0,2,UIntPtr.Zero);}
 finally{keybd_event(0x12,0,2,UIntPtr.Zero);}
 }
 var sw=Stopwatch.StartNew();
 while(sw.ElapsedMilliseconds<12000){
 EscapeCheck();IntPtr fg=GetForegroundWindow();
 if(fg==hwnd&&IsWindowEnabled(hwnd)&&!IsWindowVisible(end.dialog)){
 Thread.Sleep(350);Guard();return;
 }
 Check(fg==end.dialog||fg==hwnd||fg==IntPtr.Zero,"已切换窗口，停止连续挑战。");
 Thread.Sleep(50);
 }
 throw new Exception("未确认新局已开始，已停止。");
 }
 static bool ParseGoal(string text,out int goal){
 return int.TryParse(text,out goal)&&goal>0;
 }
 static int ReadGoal(bool total){
 for(;;){
 Console.Write((total?"目标总局数":"目标胜局数")+"（输入正整数并按回车，Esc 取消）：");
 string digits="";
 for(;;){
 var k=Console.ReadKey(true);
 if(k.Key==ConsoleKey.Escape)return 0;
 if(k.Key==ConsoleKey.Enter){Console.WriteLine();break;}
 if(k.Key==ConsoleKey.Backspace&&digits.Length>0){digits=digits.Substring(0,digits.Length-1);Console.Write("\b \b");}
 else if(k.KeyChar>='0'&&k.KeyChar<='9'){digits+=k.KeyChar;Console.Write(k.KeyChar);}
 else if(k.KeyChar!='\0'){digits+=k.KeyChar;Console.Write(k.KeyChar);}
 }
 int goal;if(ParseGoal(digits,out goal))return goal;
 Console.WriteLine("请输入大于 0 的整数，例如 5。");
 }
 }
 static void Challenge(Action play,Action<EndRound> next,int goal=1,bool total=false){
 long losses=0,wins=0;
 for(;;){
 if(total)Console.WriteLine("第 {0}/{1} 局 | {2} 胜 {3} 负",wins+losses+1,goal,wins,losses);
 else Console.WriteLine("第 {0} 局 | 已胜 {1}/{2} | 已负 {3}",wins+losses+1,wins,goal,losses);
 try{play();return;}
 catch(EndRound end){
 if(end.outcome==Outcome.Won)wins++;
 else if(end.outcome==Outcome.Lost)losses++;
 else return;
 long played=wins+losses;
 Console.WriteLine("本局{0}，猜雷 {1} 次，最后发出点击：{2}",end.outcome==Outcome.Won?"获胜":"失败",guessCount,lastMove);
 Console.WriteLine("已完成 {0} 局 | {1} 胜 {2} 负 | 胜率 {3:P1}",played,wins,losses,(double)wins/played);
 if((total?played:wins)>=goal){
 Console.WriteLine("目标达成，保留最后一局结算画面。");
 if(menuWindow!=IntPtr.Zero&&GetForegroundWindow()==end.dialog)SetForegroundWindow(menuWindow);
 return;
 }
 next(end);
 }
 }
 }
 static void TotalTest(){
 var keys=new Queue<char>("666660");int sessions=0;
 MenuLoop(()=>keys.Dequeue(),m=>{
 string seq=new[]{"L","LLL","WWW","WLLW","WLWLWLWLLL"}[sessions++];
 int i=0,restarts=0;
 Challenge(()=>{throw new EndRound(IntPtr.Zero,IntPtr.Zero,seq[i++]=='W'?Outcome.Won:Outcome.Lost);},e=>restarts++,seq.Length,m=='6');
 Check(i==seq.Length&&restarts==i-1,"round count");
 });
 Check(sessions==5&&keys.Count==0,"mode 6 menu");
 Console.WriteLine("mode 6 total PASS");
 } static void GoalTest(){
 int goal;Check(ParseGoal("3",out goal)&&goal==3&&!ParseGoal("0",out goal)&&!ParseGoal("-1",out goal)&&!ParseGoal("2.5",out goal)&&!ParseGoal("999999999999",out goal),"input");
 foreach(string seq in new[]{"LWLWW","WWW","LLW","W"}){
 int i=0;var restarts="";
 Challenge(()=>{throw new EndRound(IntPtr.Zero,IntPtr.Zero,seq[i++]=='W'?Outcome.Won:Outcome.Lost);},e=>restarts+=e.outcome==Outcome.Won?"W":"L",seq.Count(c=>c=='W'));
 Check(i==seq.Length&&restarts==seq.Substring(0,seq.Length-1),"goal");
 }
 Console.WriteLine("target wins PASS");
 }
 static void LoopTest(){TotalTest();MenuTest();GoalTest();DelayTests();
 Check(Identify("游戏失败","")==Outcome.Lost&&Identify("扫雷","很遗憾，您输了。")==Outcome.Lost,"loss");
 Check(Identify("游戏胜利","")==Outcome.Won&&Identify("扫雷","恭喜，您赢了！")==Outcome.Won,"win");
 Check(Identify("新游戏","是否重新开始？")==Outcome.Other&&!Again("重新开始这个游戏(R)")&&Again("再玩一局(&P)"),"dialog");
 int n=0,r=0;Challenge(()=>{n++;throw new EndRound(IntPtr.Zero,IntPtr.Zero,n<4?Outcome.Lost:Outcome.Won);},e=>r++);
 Check(n==4&&r==3,"loop");
 bool stopped=false;
 try{Challenge(()=>{throw new Exception("stop");},e=>r++);}catch(Exception e){stopped=e.Message=="stop";}
 Check(stopped&&r==3,"stop");Console.WriteLine("loop PASS");
 }
 static int Decode(int[] pix,int stride,int x,int y){
 int[] a=new int[7];int bg=0,t=0,dark=0,mid=0,upper=0,lower=0,un=0,ln=0;
 for(int j=-7;j<=7;j++)for(int k=-7;k<=7;k++){
 int rgb=pix[(y+j)*stride+x+k],r=(rgb>>16)&255,g=(rgb>>8)&255,b=rgb&255;
 int hi=Math.Max(r,Math.Max(g,b)),lo=Math.Min(r,Math.Min(g,b));
 if(b-r>43&&b-g>12&&b>100)t++;
 if(lo>148&&hi-lo<52)bg++;
 if(Math.Abs(j)<=2&&Math.Abs(k)<=6&&r<155&&g<155&&b-r>25&&b-g>15)mid++;if(Math.Abs(k)>5||Math.Abs(j)>6)continue;
 if(hi<125)dark++;
 if(r-g>35&&r-b>23&&g<145){
 if(j>=-4&&j<=-2){upper+=k;un++;}
 if(j>=2&&j<=4){lower+=k;ln++;}
 }
 if(r<140&&g<148&&b-r>32&&b-g>20)a[b<130?4:1]++;
 if(g-r>21&&g-b>13&&r<136)a[2]++;
 if(r-g>38&&r-b>26&&g<140)a[r<116?5:3]++;
 if(g-r>38&&b-r>38&&Math.Abs(g-b)<22&&r<130)a[6]++;
 }
 if(t>=135&&bg<64)return -1;
 if(bg<85){if(bg>=42&&t<130&&mid>=6&&mid<=18&&a[1]+a[4]>=18)return 1;return -9;}
 if(a[1]+a[4]>=6 && a[1]+a[4]>a[6])return mid>=21?4:1;
  if(a[3]+a[5]>=6){
 int wide=0,baseWidth=0,stem=0;
 for(int row=-7;row<=7;row++){
 int span=0;
 for(int dx=-7;dx<=7;dx++){
 int px=pix[(y+row)*stride+x+dx],red=(px>>16)&255,blue=px&255,green=(px>>8)&255;
 if(red-green>42&&red-blue>42&&green<126)span++;
 }
 if(row<=-3)wide=Math.Max(wide,span);
 if(row>=3){baseWidth=Math.Max(baseWidth,span);stem+=span;}
 }
 if(wide>=7&&baseWidth<=5&&stem>=5&&stem<=21)return 7;
 if(a[2]>=12&&a[3]+a[5]>=12)return -9;
 if(un>=3&&ln>=3){
 double delta=(double)lower/ln-(double)upper/un;
 if(delta>=2.15)return 5;
 if(delta<=1.35&&a[3]>=3)return 3;
 }
 return a[5]>a[3]?5:3;
 }
 int n=a.Max();
 return n>=6?Array.IndexOf(a,n):dark<3&&bg>=155?0:-9;
 }
 static int bx,by,bw,bh;
 static int[] Grab(int x,int y,int w,int h){
 Stable();
 using(var bmp=new System.Drawing.Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
 using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(x,y,0,0,bmp.Size);
 var data=bmp.LockBits(new System.Drawing.Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,bmp.PixelFormat);
 int[] pix=new int[w*h];try{Marshal.Copy(data.Scan0,pix,0,pix.Length);}finally{bmp.UnlockBits(data);}
 return pix;
 }
 } static int[] SpanOf(int[] a){
 int peak=a.Max(),start=-1,l=0,r=0;
 for(int i=0;i<=a.Length;i++){
 if(i<a.Length&&a[i]>peak*0.32){if(start<0)start=i;}
 else if(start>=0){if(i<a.Length && a.Skip(i+1).Take(5).Any(z=>z>peak*0.32))continue;if(i-start>r-l){l=start;r=i;}start=-1;}
 }
 return new int[]{l,r-l};
 }
 static int Light(int c){return ((c>>16)&255)+2*((c>>8)&255)+(c&255);}
 static bool Grid(int[] p,int w,int h){
 int max=Math.Min(w/30,h/16);
 if(max<14)return false;
 double[] xs=new double[w],ys=new double[h];
 for(int y=4;y<h-4;y+=1)for(int x=4;x<w-4;x++){
 int i=y*w+x,l=Light(p[i]);
 xs[x]+=Math.Max(0,Math.Min(Light(p[i-4]),Light(p[i+4]))-l)/(4.0*h);
 ys[y]+=Math.Max(0,Math.Min(Light(p[i-4*w]),Light(p[i+4*w]))-l)/(4.0*w);
 }
 double best=0;int left=0,top=0,width=0,height=0;
 for(int span=420;span<=max*30+29&&span<w;span++){
 int tall=(int)Math.Round(span*16.0/30);if(tall>h-2)continue;
 int cx=(w-span)/2,ax=0,ay=0;double sx=0,sy=0;
 for(int start=Math.Max(1,cx-6);start<=Math.Min(w-1-span,cx+6);start++){
 double sum=0;int hits=0;
 for(int j=1;j<30;j++){double val=xs[start+(int)Math.Round(j*span/30.0)];sum+=Math.Min(100,val);if(val>6)hits++;}
 if(hits>=22&&sum>sx){sx=sum;ax=start;}
 }
 if(sx==0)continue;
 for(int start=Math.Max(1,(h-tall)/2);start<h-tall;start++){
 double sum=0;int hits=0;
 for(int j=0;j<=16;j++){double val=ys[start+(int)Math.Round(j*tall/16.0)];sum+=Math.Min(100,val);if(val>6)hits++;}
 sum-=Math.Abs(start-(h-tall)/2-21)*0.8;if(hits>=13&&sum>sy){sy=sum;ay=start;}
 }
 if(sy>0&&sx+sy>best){best=sx+sy;left=ax;top=ay;width=span;height=tall;}
 }
 if(best==0)return false;
 int tile=(int)Math.Round(width/30.0);if(Math.Abs(tile*30-width)<=1){width=tile*30;height=tile*16;}bx=left;by=top;bw=width;bh=height;return true;
 }
 static void ResumeTests(){
 Init(30,16);
 foreach(int size in new[]{15,18,22,27,36,48}){
 int w=30*size+76,h=16*size+129;
 foreach(int count in new[]{25,174,350,380}){
 var p=Enumerable.Repeat(0xcbdbea,w*h).ToArray();
 for(int y=0;y<=16*size;y++)for(int x=0;x<=30*size;x++)
 p[(87+y)*w+38+x]=x%size==0||y%size==0?0x182443:((y/size*30+x/size)*137%480<count?0xe5ebf8:0x5082e4);
 Locate(p,w,h);
 Check(all.All(i=>Math.Abs(points[i].X-(38+(i%30+.5)*size))<=1&&Math.Abs(points[i].Y-(87+(i/30+.5)*size))<=1),"partial grid "+size+"/"+count);
 }}
 var v=all.Select(i=>-1).ToArray();
 int[] nums={0,1,0,2,0,2,0,1,2,2};
 for(int j=0;j<nums.Length;j++)v[j/2*W+j%2]=nums[j];
 foreach(char mode in "124"){
 var picks=ModePlan(v,mode);Check(picks.Length>0&&picks.All(i=>v[i]==-1),"resume");
 }
 Console.WriteLine("24 partial layouts and 3 resume modes PASS");
 }
 static void Locate(int[] pix,int w,int h){
 if(!Grid(pix,w,h)){int[] xs=new int[w],ys=new int[h];
 for(int i=0;i<pix.Length;i++){
 int c=pix[i],b=c&255,g=(c>>8)&255,r=(c>>16)&255;
 if(b>100&&b-r>43&&b-g>12){xs[i%w]++;ys[i/w]++;}
 }
 var x=SpanOf(xs);var y=SpanOf(ys);
  bx=x[0];by=y[0];bw=x[1];bh=y[1];
 if(w==616&&h==410){
 int strong=0;
 for(int row=0;row<16;row++)for(int col=1;col<30;col++){
 int k=(90+18*row)*w+38+18*col;
 int edge=Math.Min(pix[k]&255,pix[k-1]&255);
 if(edge+22<Math.Max(pix[k-6]&255,pix[k+6]&255))strong++;
 }
 if(strong>260){bx=38;by=81;bw=540;bh=288;}
 }
 } Check(bw>=420&&bh>=224&&Math.Abs(bw*16.0/(bh*30)-1)<0.035,"未找到完整的蓝色高级盘，请确认棋盘完整可见且没有被遮挡。");
 points=all.Select(i=>new PT{X=box.L+bx+(int)((i%30+.5)*bw/30),Y=box.T+by+(int)((i/30+.5)*bh/16)}).ToArray();
 }
 static int[] DecodeBoard(int[] src){
 int[] dest=new int[540*288];
 for(int y=0;y<288;y++){
 int row=(int)((y+.5)*bh/288)*bw;
 for(int x=0;x<540;x++)dest[y*540+x]=src[row+(int)((x+.5)*bw/540)];
 }
 return all.Select(i=>Decode(dest,540,9+i%30*18,9+i/30*18)).ToArray();
 }
 static int[] Frame(){
 return DecodeBoard(Grab(box.L+bx,box.T+by,bw,bh));
 }
 static void SizeTest(){
 Init(30,16);
 foreach(int size in new[]{15,18,22,27,36,48}){
 int w=30*size+76,h=16*size+129;
 var screen=new int[w*h];
 for(int y=0;y<size*16;y++)for(int x=0;x<size*30;x++)
 screen[(y+87)*w+38+x]=(x%size==0||y%size==0)?0x152245:0x5482df;
 Console.WriteLine(size);Locate(screen,w,h);Console.WriteLine("{0} {1} {2} {3}",bx,by,bw,bh);
 Check(all.All(i=>Math.Abs(points[i].X-(38+(i%30+.5)*size))<=1&&Math.Abs(points[i].Y-(87+(i/30+.5)*size))<=1),"centers");
 Check(DecodeBoard(Enumerable.Repeat(0x5482df,bw*bh).ToArray()).All(n=>n==-1),"resize");
 }
 Console.WriteLine("6 sizes PASS");
 }
 static bool Central(PT p,PT q,int width,int height){
 return Math.Abs(q.X-p.X)<=Math.Min(4,width/120)&&Math.Abs(q.Y-p.Y)<=Math.Min(4,height/64);
 }
 static void Aim(int i,int attempt){
 PT p=points[i];Stable();
 Check(GetAncestor(WindowFromPoint(p),2)==hwnd,Cell(i)+" 被其他窗口或弹窗遮挡，未点击。");
 Check(SetCursorPos(p.X,p.Y),"无法设置光标位置。");
 Thread.Sleep(attempt==0?21:45);
 string why="";
 for(int n=0;n<5;n++){
 if(n>0)Thread.Sleep(24);
 Stable();PT now;
 if(!GetCursorPos(out now)){why="系统未返回光标位置";continue;}
 if(!Central(p,now,bw,bh)){
 why="光标偏离格心，横向 "+(now.X-p.X)+" 像素，纵向 "+(now.Y-p.Y)+" 像素";
 continue;
 }
 if(GetAncestor(WindowFromPoint(now),2)!=hwnd){why="光标下方不是扫雷窗口，可能出现遮挡或弹窗";continue;}
 return;
 }
 throw new Exception(Cell(i)+" 未点击："+why+"。");
 }
 static int TileAt(int i){
 PT p=points[i];
 int[] patch=Grab(p.X-8,p.Y-8,17,17);
 return Decode(patch,17,8,8);
 }
 static string lastMove="尚未点击",decision="逻辑推定";
 static int guessCount=0;
 static void ClickCell(int i,int attempt){
 Aim(i,attempt);lastMove=Cell(i)+" / "+(attempt>0?"重试":decision);if(attempt==0&&decision.Contains("猜雷"))guessCount++;
 mouse_event(2,0,0,0,UIntPtr.Zero);
 try{Thread.Sleep(attempt==0?20:42);}finally{mouse_event(4,0,0,0,UIntPtr.Zero);}
 Thread.Sleep(12);
 }
 static bool Opened(int n){return n>=0||n==-4;}
 static int[] MaskOld(int[] old,int[] raw){
 var v=(int[])raw.Clone();
 if(old!=null)foreach(int i in all)if(old[i]==-4&&v[i]!=-1)v[i]=-4;
 return v;
 }
 static int[] Confirm(int[] old,int[] last,Func<int[]> frame,Action<int,int> click,Func<long> clock,Action pause,bool log){
 long start=clock(),since=start;int tries=0;
 int[] prev=null;string why="画面未稳定";
 while(clock()-start<4000){
 var v=MaskOld(old,frame());
 if(old!=null){
 int closed=Array.FindIndex(all,j=>Opened(old[j])&&v[j]==-1);
 if(closed>=0){
 why=Cell(closed)+" 已开格重新变为隐藏，可能换局";
 if(clock()-since>=450)throw new Exception(why+"，未点击。");
 prev=null;pause();continue;
 }
 var diff=all.Where(j=>old[j]>=0&&v[j]!=old[j]).ToArray();
 if(diff.Length>0){
 why=Cell(diff[0])+" 读数变化";
 if(clock()-since<220){prev=null;pause();continue;}
 Check(diff.Length<=8,"多处读数同时变化，未点击。");
 foreach(int j in diff)v[j]=-4;
 if(log&&prev!=null&&prev.SequenceEqual(v)&&clock()-since<350)Console.WriteLine("暂停使用这些数字："+string.Join("、",diff.Select(Cell)));
 }
 }
 if(prev!=null&&prev.SequenceEqual(v)){
 int bad=Array.IndexOf(v,-9);
 if(bad>=0&&(clock()-since<280||v.Count(x=>x==-9)>8))why="未识别格 "+Cell(bad);
 else if(bad<0&&all.Any(i=>v[i]==0&&near[i].Any(j=>v[j]==-1)))why="空白区域尚未完全展开";
 else if(old==null||last.Any(j=>Opened(v[j])||v[j]==-9)||all.Any(j=>old[j]==-1&&Opened(v[j])))return v;
  else if(bad>=0||!old.SequenceEqual(v)){
 why="正在重新核对未展开的目标格";
 if(clock()-since>=420+tries*200){
 if(tries>=3)throw new Exception("重新推算后仍未展开，已重试 3 次");
 int target=RecoveryTarget(v,last,tries);
 if(target>=0){
 tries++;
 if(log)Console.WriteLine("重新读盘后确认 "+Cell(target)+" 安全，补点 "+tries+"/3。");
 click(target,tries);if(log)Park();
 last=new[]{target};old=(int[])v.Clone();since=clock();prev=null;pause();continue;
 }
 why="盘面存在不确定格，暂时没有能确认的安全格";
 }
 }

 else{
 int i=last[0];Check(v[i]==-1,"目标格已改变，停止重试");
 why=Cell(i)+" 未展开";
 if(clock()-since>=350+tries*250){
 Check(tries<3,why+"，已重试 3 次");
 tries++;if(log)Console.WriteLine("{0}，第 {1} 次重试",why,tries);
 click(i,tries);if(log)Park();since=clock();prev=null;pause();continue;
 }
 }
 }
 prev=v;pause();
 }
 throw new Exception("读盘超时，"+why);
 }
 static void DriftTest(){
 Init(30,16);long t=0;var old=all.Select(i=>-1).ToArray();old[5]=3;
 var current=(int[])old.Clone();current[5]=2;current[0]=1;
 Action<int,int> abort=(i,n)=>{throw new Exception("unexpected retry");};
 var r=Confirm(old,new[]{0},()=>current,abort,()=>t,()=>t+=35,false);
 Check(t<350&&r[5]==-4&&Plan(r,true).Length==0,"persistent");
 current[1]=1;
 var r2=Confirm(r,new[]{1},()=>current,abort,()=>t,()=>t+=35,false);
 Check(r2[5]==-4,"carry");
 t=0;
 var r3=Confirm(old,new[]{0},()=>{current[5]=t<100?2:3;return current;},abort,()=>t,()=>t+=35,false);
 Check(r3[5]==3,"transient");
 current[5]=-1;bool stop=false;
 try{Confirm(old,new[]{0},()=>current,abort,()=>t,()=>t+=35,false);}catch(Exception e){stop=e.Message.Contains("换局");}
 Check(stop,"reset");Console.WriteLine("drift, no guess, carry, transient, reset PASS");
 }
 static void Park(){
 Stable();
 PT p=new PT{X=box.L+bx-10,Y=box.T+by+bh/2};
 if(p.X>box.L+5&&GetAncestor(WindowFromPoint(p),2)==hwnd)SetCursorPos(p.X,p.Y);
 }
 static int[] Plan(int[] v,bool risk){
 if(!v.Contains(-9)&&!v.Contains(-4))return Batch(v,risk);
 var partial=v.Select(x=>x==-9?-1:x).ToArray();
 var d=Solve(partial);
  var direct=all.Where(i=>v[i]==-1&&d[i]==-3).Take(6).ToArray();
 if(direct.Length>0)return direct;
 int found=Choose(partial,false,v);
 return found<0?new int[0]:new[]{found};
 }
 static int[] Update(int[] old,int[] last){
 Park();
 var sw=Stopwatch.StartNew();
 return Confirm(old,last,Frame,ClickCell,()=>sw.ElapsedMilliseconds,()=>Thread.Sleep(32),true);
 }
 static void RetryTest(){
 Init(30,16);
 var orig=all.Select(i=>-1).ToArray();var next=(int[])orig.Clone();next[0]=1;
 long ms=0;int presses=0;
 var result=Confirm(orig,new[]{0},()=>presses<2?orig:next,(i,n)=>{Check(i==0,"target");presses++;},()=>ms,()=>ms+=40,false);
 Check(presses==2&&result[0]==1,"retry");
 presses=0;
 result=Confirm(orig,new[]{0,1},()=>next,(i,n)=>presses++,()=>ms,()=>ms+=40,false);
 Check(presses==0&&result[1]==-1,"partial");
 bool stopped=false;
 try{Confirm(orig,new[]{0},()=>orig,(i,n)=>presses++,()=>ms,()=>ms+=40,false);}catch(Exception e){stopped=e.Message.Contains("已重试");}
 Check(stopped&&presses==3,"limit");
 Console.WriteLine("retry, partial, limit PASS");
 }
 static void VisionTest(){
 int[] p=new int[400];int[] colors={0xd9e2ea,0x5750f7,0x286721,0xcb2430,0x161575,0x620f19,0x137071};
 for(int n=0;n<7;n++){
 for(int i=0;i<400;i++)p[i]=0xd9e2ea;
 for(int j=5;j<=14;j++)for(int k=9;k<=11;k++)p[j*20+k]=colors[n];
 if(n==4)for(int y=11;y<=12;y++)for(int x=5;x<=14;x++)p[y*20+x]=colors[n];Check(Decode(p,20,10,10)==n,"decode "+n);
 }
 Check(Decode(Enumerable.Repeat(0x5482df,400).ToArray(),20,10,10)==-1,"hidden");
 }
 static string Cell(int i){return "第"+(1+i/W)+"行第"+(1+i%W)+"列";} class Rule{public int[] a;public int n,source;}
 static int[] Solve(int[] v){
 int[] d=(int[])v.Clone();
 for(;;){
 var rules=all.Where(i=>v[i]>=0).Select(i=>new Rule{source=i,a=near[i].Where(j=>d[j]==-1).ToArray(),n=v[i]-near[i].Count(j=>d[j]==-2)}).ToList();
 bool changed=false;
 int from=0,other=-1;Action<int[],int> apply=(a,n)=>{
 if(n<0||n>a.Length)throw new Contradiction("数字矛盾，涉及 "+Cell(from)+"（读成 "+v[from]+"）"+(other<0?"":" 和 "+Cell(other)+"（读成 "+v[other]+"）"));
 if(n==0||n==a.Length)foreach(int j in a){
 int z=n==0?-3:-2;
 if(d[j]!=-1&&d[j]!=z)throw new Contradiction("推理冲突，涉及 "+Cell(from)+" 与 "+Cell(j));
 if(d[j]==-1){d[j]=z;changed=true;}
 }};
 foreach(var r in rules){from=r.source;apply(r.a,r.n);}
 if(changed)continue;
 rules.RemoveAll(r=>r.a.Length==0);
 foreach(var r in rules)foreach(var q in rules){
 if(r.n<=q.n)continue;
 var diff=r.a.Except(q.a).ToArray();
 if(diff.Length<=r.n-q.n){from=r.source;other=q.source;apply(diff,r.n-q.n);apply(q.a.Except(r.a).ToArray(),0);}
 }
 if(!changed)return d;
 }
 }
 static Random rand=new Random();
   static int[] BeforeClick(int[] v,char mode,Func<int[]> read,Action pause){
 var safe=ModePlan(v,'1');
 if(v.Count(Opened)>=381||safe.Length>0||mode=='1'||v.All(n=>n==-1))return safe;
 // Use fresh observations, without the old suspect mask.
 int[] a=null,b=null;
 for(int k=0;k<10;k++){
 pause();var c=read();
 var m=a==null?null:MergeFrames(v,a,b,c);
 a=b;b=c;
 if(m==null)continue;
 Array.Copy(m,v,v.Length);
 safe=ModePlan(v,'1');
 if(safe.Length>0){
 Console.WriteLine("复读发现安全格，取消猜雷："+Cell(safe[0]));return safe;
 }
 var guess=ModePlan(v,mode);
 if(!SameEvidence(m,read(),guess)){a=null;b=null;continue;}
 return guess;
 }
 throw new Contradiction("猜雷前画面未稳定");
 }
 static void PriorityTest(){
 Init(30,16);
 var v=all.Select(i=>-1).ToArray();
 for(int k=0;k<17;k++)v[31+(k/10)*90+(k%10)*3]=k==16?3:6;
 v[479]=-4;v[478]=-9;
 var p=ModePlan(v,'1');
 Check(p.Length>0&&v[p[0]]==-1&&near[p[0]].All(j=>v[j]<0),"global-only safe");
 var stale=all.Select(i=>-1).ToArray();stale[0]=-4;stale[1]=1;
 var fresh=(int[])stale.Clone();fresh[0]=1;
 var r=BeforeClick(stale,'4',()=>fresh,()=>{});
 Check(stale[0]==1&&r.Length>0&&r.All(i=>i==2||i==32),"restore clue before guess");
 Console.WriteLine("global-only safe, re-read before guess PASS");
 }
static int[] ModePlan(int[] v,char mode){if(v.Count(Opened)>=381)return new int[0];
 var result=Plan(v,mode=='2'||mode=='4');
 if(mode!='4'||result.Length>0||(!v.Contains(-4)&&!v.Contains(-9)))return result;
 if(v.Count(Opened)>=381)return new int[0];
 var partial=v.Select(x=>x==-9?-1:x).ToArray();
 int i=Choose(partial,true,v);
 if(i<0)return new int[0];
 Console.WriteLine("模式 4：跳过 {0} 个存疑格，选择 {1}。",v.Count(z=>z==-4||z==-9),Cell(i));
 return new[]{i};
 }
 static void GuessTest(){
 Init(30,16);
 foreach(int issue in new[]{-4,-9}){
 var v=all.Select(j=>-1).ToArray();
 for(int j=0;j<25;j++)v[(j/7)*120+(j%7)*4]=1;
 v[479]=issue;
 Check(ModePlan(v,'1').Length==0,"mode 1");
 var p=ModePlan(v,'4');Check(p.Length==1&&v[p[0]]==-1,"mode 4");
 }
 var a=all.Select(j=>-1).ToArray();a[0]=3;a[300]=-9;
 int target=ModePlan(a,'4').Single();
 Check(!near[0].Contains(target)&&a[target]==-1,"forced mine");
 var b=all.Select(j=>-4).ToArray();b[0]=-9;
 Check(ModePlan(b,'4').Length==0,"no hidden");
 Console.WriteLine("mode 4 partial guessing PASS");
 }
 static bool legacy=false,bench=false;
 static int fallbackCount,exactCount,treeCount;
 static double Bin(int n,int k){
 if(k<0||k>n)return 0;
 k=Math.Min(k,n-k);double z=1;for(int j=1;j<=k;j++)z=z*(n-j+1)/j;return z;
 }
 class Region{
 public int[] cells;
 public double[] ways;
 public double[][] hits;
 }
 static double[] Combine(double[] a,double[] b,int max){
 var c=new double[Math.Min(max+1,a.Length+b.Length-1)];
 for(int i=0;i<a.Length&&i<c.Length;i++)if(a[i]>0)
 for(int j=0;j<b.Length&&i+j<c.Length;j++)c[i+j]+=a[i]*b[j];
 return c;
 }
 static int Choose(int[] v,bool risk,int[] original=null,int[] proof=null){
 if(legacy||W!=30||H!=16||v.Contains(-9))return LocalPick(v,risk,original);
 if(v.All(x=>x==-1)&&original==null)return 62;
 var d=Solve(v);
 int[] u=all.Where(i=>d[i]==-1).ToArray();if(proof==null)foreach(int j in all)if(d[j]==-3&&(original==null||original[j]==-1))return j;
 if(u.Length==0)return -1;
 int left=99-d.Count(x=>x==-2);
 if(left<0||left>u.Length)throw new Contradiction("剩余雷数与读盘不符");
 var rules=all.Where(i=>v[i]>=0).Select(i=>new Rule{a=near[i].Where(j=>d[j]==-1).ToArray(),n=v[i]-near[i].Count(j=>d[j]==-2)}).Where(r=>r.a.Length>0).ToList();
 var edge=new HashSet<int>(rules.SelectMany(r=>r.a));
 int free=u.Length-edge.Count;
 var regions=new List<Region>();int budget=900000;
 while(rules.Count>0){
 var set=new HashSet<int>(rules[0].a);var rr=new List<Rule>();
 for(;;){var batch=rules.Where(r=>r.a.Any(set.Contains)).ToList();if(batch.Count==0)break;
 foreach(var r in batch){rr.Add(r);rules.Remove(r);set.UnionWith(r.a);}}
 // Walk adjacent constraints first to keep the number of open constraints small.
 var order=new List<int>();var todo=new HashSet<int>(set);
 while(todo.Count>0){
 var best=rr.Where(r=>r.a.Any(todo.Contains)).OrderBy(r=>r.a.Count(todo.Contains)).First();
 foreach(int j in best.a.Where(todo.Contains).OrderByDescending(i=>rr.Count(r=>r.a.Contains(i))).ToArray()){todo.Remove(j);order.Add(j);}
 }
 int m=order.Count;
 var reg=new Region{cells=order.ToArray(),ways=new double[m+1],hits=order.Select(i=>new double[m+1]).ToArray()};
 var by=order.Select(i=>Enumerable.Range(0,rr.Count).Where(j=>rr[j].a.Contains(i)).ToArray()).ToArray();
 var rem=rr.Select(r=>r.n).ToArray();var slots=rr.Select(r=>r.a.Length).ToArray();
 var chosen=new int[m];Action<int,int> walk=null;
 walk=(k,count)=>{
 if(--budget<0||count>left)return;
 if(k==m){reg.ways[count]++;for(int j=0;j<count;j++)reg.hits[chosen[j]][count]++;return;}
 for(int b=0;b<=1;b++){
 bool ok=true;
 foreach(int j in by[k]){slots[j]--;rem[j]-=b;if(rem[j]<0||rem[j]>slots[j])ok=false;}
 if(ok){if(b==1)chosen[count]=k;walk(k+1,count+b);}
 foreach(int j in by[k]){slots[j]++;rem[j]+=b;}
 if(budget<0)return;
 }
 };
 walk(0,0);
 if(budget<0){fallbackCount++;return LocalPick(v,risk,original);}
 regions.Add(reg);
 }
 var plain=Enumerable.Range(0,Math.Min(left,free)+1).Select(k=>Bin(free,k)).ToArray();
 double[] frontier={1};
 foreach(var r in regions)frontier=Combine(frontier,r.ways,left);
 double total=0,freeHits=0;
 for(int k=0;k<frontier.Length;k++){total+=frontier[k]*Bin(free,left-k);if(free>0)freeHits+=frontier[k]*Bin(free-1,left-k-1);}
 if(total<=0)throw new Contradiction("全盘布局与 99 颗雷不符");
 exactCount++;
 var p=new double[v.Length];foreach(int i in u)p[i]=freeHits/total;
 foreach(var r in regions){
 var rest=plain;foreach(var other in regions)if(other!=r)rest=Combine(rest,other.ways,left);
 for(int j=0;j<r.cells.Length;j++){
 double hits=0;
 for(int k=0;k<r.ways.Length&&k<=left;k++)if(left-k<rest.Length)hits+=rest[left-k]*r.hits[j][k];
 p[r.cells[j]]=hits/total;
 }}
 var allowed=u.Where(i=>original==null||original[i]==-1).ToArray();if(allowed.Length==0)return -1;if(proof!=null)foreach(int i in allowed)if(p[i]==0)proof[i]=-3;foreach(int i in allowed)if(p[i]==0)return i;
 if(!risk)return -1;
 int pick=-1;
 if(original==null&&u.Length<=14&&total<=100)pick=EndPick(u,d,v,left);
 if(pick<0){
 double low=allowed.Min(i=>p[i]);
 pick=allowed.Where(i=>p[i]<1&&p[i]<=low+0.008).OrderByDescending(i=>{
 double zero=1;int known=0;
 foreach(int j in near[i]){if(d[j]==-2)zero=0;else if(d[j]==-1)zero*=1-p[j];else known++;}
 return zero+0.04*known-35*p[i];
 }).DefaultIfEmpty(-1).First();
 }
 if(pick>=0)decision="猜雷，估算雷率 "+p[pick].ToString("P1");if(!bench&&pick>=0)Console.WriteLine("全盘估算：{0} 雷率 {1:P1}",Cell(pick),p[pick]);
 return pick;
 }
 static int EndPick(int[] u,int[] d,int[] v,int left){
 int n=u.Length;var worlds=new List<int[]>();var pos=new int[v.Length];
 for(int i=0;i<n;i++)pos[u[i]]=1<<i;
 var clauses=all.Where(i=>v[i]>=0&&near[i].Any(j=>pos[j]!=0)).Select(i=>new[]{near[i].Sum(j=>pos[j]),v[i]-near[i].Count(j=>d[j]==-2)}).ToArray();
 var pop=new int[1<<n];
 for(int mask=0;mask<pop.Length;mask++){
 pop[mask]=pop[mask>>1]+(mask&1);
 if(pop[mask]!=left||clauses.Any(c=>pop[mask&c[0]]!=c[1]))continue;
 worlds.Add(u.Select(i=>(mask&pos[i])!=0?-1:near[i].Count(j=>d[j]==-2||(pos[j]&mask)!=0)).ToArray());
 }
 int budget=18000,root=-1;
 Func<List<int[]>,int,int> search=null;
 search=(group,used)=>{
 if(group.Count<=1)return group.Count;
 int best=1;
 for(int i=0;i<n;i++){
 if((used&(1<<i))!=0)continue;
 if(--budget<0)return 0;
 int alive=group.Count(g=>g[i]>=0);if(alive<=best)continue;
 var parts=group.Where(g=>g[i]>=0).GroupBy(g=>g[i]).ToArray();
 if(parts.Length<2)continue;
 int wins=0;foreach(var part in parts){wins+=search(part.ToList(),used|(1<<i));if(budget<0)return 0;}
 if(wins>best){best=wins;if(used==0)root=i;}
 if(best==group.Count)break;
 }
 return best;
 };
 search(worlds,0);
 if(root<0||budget<0)return -1;treeCount++;return u[root];
 }
 static void Benchmark(int count,bool same){
 bench=true;Init(30,16);
 var wins=new int[2];int both=0;
 var sw=Stopwatch.StartNew();
 for(int game=0;game<count;game++){
 var rng=new Random(234567+game);var perm=all.OrderBy(i=>rng.Next()).ToArray();
 int won=0;
 for(int version=0;version<2;version++){
 legacy=version==0;rand=new Random(game+7);
 int start=legacy&&!same?0:62;
 var mine=new bool[480];foreach(int j in perm.Where(i=>i!=start&&!near[start].Contains(i)).Take(99))mine[j]=true;
 var v=all.Select(i=>-1).ToArray();int opened=0;
 for(int turn=0;turn<480;turn++){
 var batch=turn==0?new[]{start}:Batch(v,true);if(batch.Length==0)throw new Exception("stalled");
 var q=new Queue<int>(batch);bool lost=false;
 while(q.Count>0){
 int i=q.Dequeue();if(v[i]>=0)continue;
 if(mine[i]){lost=true;break;}
 v[i]=near[i].Count(j=>mine[j]);opened++;
 if(v[i]==0)foreach(int j in near[i])if(v[j]<0)q.Enqueue(j);
 }
 if(lost)break;
 if(opened==381){wins[version]++;won++;break;}
 }
 }
 if(won==2)both++;
 if((game+1)%100==0||game+1==count)Console.Error.WriteLine("N={0} old={1} new={2} both={3} exact={4} fallback={5} tree={6} ms={7}",game+1,wins[0],wins[1],both,exactCount,fallbackCount,treeCount,sw.ElapsedMilliseconds);
 }
 }
static int LocalPick(int[] v,bool risk,int[] original=null){
 if(v.All(x=>x==-1)&&original==null)return 0;
 var d=Solve(v);
 var safe=all.Where(i=>d[i]==-3&&(original==null||original[i]==-1)).OrderByDescending(i=>near[i].Sum(j=>d[j]==-2?-10:d[j]==-3?2:d[j]==-1?1:0)).ToArray();
 if(safe.Length>0)return safe[0];
 var u=all.Where(i=>d[i]==-1).ToList();
 if(u.Count==0)return -1;
 // Enumerate independent frontier components. Never draw conclusions from a partial search.
 var rules=all.Where(i=>v[i]>=0).Select(i=>new Rule{source=i,a=near[i].Where(j=>d[j]==-1).ToArray(),n=v[i]-near[i].Count(j=>d[j]==-2)}).Where(r=>r.a.Length>0).ToList();
 var prob=u.ToDictionary(i=>i,i=>0.21);
 while(rules.Count>0){
 var set=new HashSet<int>(rules[0].a);var rr=new List<Rule>();
 for(;;){var batch=rules.Where(r=>r.a.Any(set.Contains)).ToList();if(batch.Count==0)break;
 foreach(var r in batch){rr.Add(r);rules.Remove(r);set.UnionWith(r.a);}}
 var order=set.OrderByDescending(i=>rr.Count(r=>r.a.Contains(i))).ToArray();
 var by=order.Select(i=>rr.Where(r=>r.a.Contains(i)).ToArray()).ToArray();
 int[] bits=new int[d.Length],hits=new int[d.Length];int total=0,budget=60000;
 Action<int> dfs=null;
 dfs=k=>{
 if(--budget<0)return;
 if(k==order.Length){total++;foreach(int j in order)hits[j]+=bits[j];return;}
 int i=order[k];
 foreach(int val in new[]{0,1}){
 bits[i]=val;d[i]=val;
 bool valid=true;
 foreach(var r in by[k]){
 int left=r.n,free=0;foreach(int j in r.a)if(d[j]<0)free++;else left-=d[j];
 if(left<0||left>free){valid=false;break;}}
 if(valid)dfs(k+1);
 d[i]=-1;
 }};
 dfs(0);if(budget<0){foreach(int i in order)prob[i]=0.5;continue;}
 if(total==0)throw new Contradiction("找不到符合数字的布局");
 foreach(int i in order){
 if(hits[i]==0&&(original==null||original[i]==-1))return i;
 prob[i]=(double)hits[i]/total;
 }
 }
 if(!risk)return -1;
 var choices=u.Where(i=>prob[i]<1&&(original==null||original[i]==-1)).OrderBy(i=>prob[i]).ThenBy(i=>near[i].Length).ThenBy(i=>rand.Next()).ToArray();
 if(choices.Length==0)return -1;
 decision="局部估计猜雷";Console.WriteLine("没有确定解，尝试估计风险较低的一格。");return choices[0];
 }
 static void MenuLoop(Func<char> select,Action<char> run){
 for(;;){
 char mode=select();
 if(mode=='0'||mode=='q'||mode=='Q'||mode==(char)27)return;
 if(mode<'1'||mode>'6')continue;
 try{run(mode);}
 catch(EndRound e){Console.WriteLine(e.outcome==Outcome.Won?"本局获胜。":"本局失败。");}
 catch(Exception e){Console.WriteLine(e.Message);}
 }
 }
 static void MenuTest(){
 var keys=new Queue<char>("5450");
 int sessions=0;
 MenuLoop(()=>keys.Dequeue(),m=>{
 int goal=new[]{2,1,3}[sessions++];
 int games=0,again=0;
 Challenge(()=>{games++;throw new EndRound(IntPtr.Zero,IntPtr.Zero,games==1?Outcome.Lost:Outcome.Won);},e=>again++,goal);
 Check(games==goal+1&&again==goal,"reset");
 });
 Check(sessions==3&&keys.Count==0,"menu return");
 Console.WriteLine("menu 5-4-5, reset and exit PASS");
 }
 static IntPtr menuWindow;
 static char SelectMode(){
 Console.WriteLine("\n────────── 主菜单 ──────────");
 Console.WriteLine("实盘校验版 | 中文 Windows 7 扫雷 | 游戏中按 Esc 返回菜单");
 Console.WriteLine("请打开无旗、无问号的蓝色高级盘（30 列 16 行）。");
 Console.WriteLine("1  只点确定安全格\n2  单局，允许猜雷\n3  只显示识别结果\n4  连续挑战，赢一局返回菜单\n5  设置目标胜局数，达标返回菜单\n6  设置总局数，胜负都计入，打完返回菜单\n0  退出程序");
 Console.Write("请选择：");
 char mode=Console.ReadKey(true).KeyChar;
 menuWindow=GetForegroundWindow();
 Console.WriteLine(mode);
 return mode;
 }
 static void Run(char mode){
 bool total=mode=='6';int target=(total||mode=='5')?ReadGoal(total):1;if(target==0)return;autoMode=mode=='4'||mode=='5'||total;if(autoMode)Console.WriteLine("连续挑战已开启，自动等待结算。");
 var games=Process.GetProcessesByName("Minesweeper");
 var roots=new List<IntPtr>();
 EnumWindows((h,l)=>{
 uint id;GetWindowThreadProcessId(h,out id);
 if(games.Any(p=>p.Id==id)&&IsWindowVisible(h)&&GetWindow(h,4)==IntPtr.Zero&&Title(h)=="扫雷")roots.Add(h);
 return true;
 },IntPtr.Zero);
 Check(roots.Count==1,"请打开一个中文 Windows 7 扫雷窗口。");
 hwnd=roots[0];GetWindowThreadProcessId(hwnd,out gamePid);
 GetAsyncKeyState(27);
 IntPtr popup=GetLastActivePopup(hwnd);
 SetForegroundWindow(Owned(popup)&&IsWindowVisible(popup)?popup:hwnd);
 Thread.Sleep(400);
 if(!autoMode){Play(mode,false);return;}
 bool fresh=false;
 if(autoMode){
 Console.WriteLine(total?"本次共打 {0} 局，胜负均计入。":"本次目标：累计赢 {0} 局。",target);
 var previous=Result(GetForegroundWindow());
 if(previous!=null){Console.WriteLine("跳过启动前的结算，不计入本次战绩。");NextRound(previous);fresh=true;}
 }
 Challenge(()=>{
 try{Guard();Play('4',fresh);}
 catch(EndRound){throw;}
 catch(Exception err){
 if(err is NoCandidate||err.Message.Contains("Esc")||err.Message.Contains("光标")||err.Message.Contains("位置改变"))throw;
 Console.WriteLine("本轮暂停："+err.Message);WaitForResult();throw;
 }
 WaitForResult(); },end=>{NextRound(end);fresh=true;},target,total);
 }
 static bool SameGame(IntPtr h){
 uint id;GetWindowThreadProcessId(h,out id);
 return h!=IntPtr.Zero&&id==gamePid;
 }
 static EndRound Probe(){
 EscapeCheck();
 Check(SameGame(hwnd)&&IsWindowVisible(hwnd),"扫雷已关闭。");
 var fg=GetForegroundWindow();
 if(fg==IntPtr.Zero)return null;
 Check(SameGame(fg),"已切换窗口，停止连续挑战。");
 if(fg==hwnd)return null;
 return Result(fg);
 }
 static void PollResult(Func<long> time, Func<EndRound> probe,Action pause,bool log){
 long start=time(),notice=0;
 while(time()-start<30000){
 var end=probe();
 if(end!=null)throw end;
 if(log&&time()-start>=notice){
 Console.WriteLine("等待动画和结算弹窗，已等 {0} 秒，Esc 可停止。",(time()-start)/1000);
 notice+=5000;
 }
 pause();
 }
 if(log)Console.WriteLine("30 秒内未检测到胜负弹窗，不会重开未结束的棋局。");
 }
 static void WaitForResult(){
 var timer=Stopwatch.StartNew();
 PollResult(()=>timer.ElapsedMilliseconds,Probe,()=>Thread.Sleep(100),true);
 }
 static void DelayTests(){
 long t=0;int count=0,restarts=0;
 Challenge(()=>{
 count++;t=0;
 long delay=count==1?12500:count==2?29800:2600;
 PollResult(()=>t,()=>t<delay?null:new EndRound(IntPtr.Zero,IntPtr.Zero,count<3?Outcome.Lost:Outcome.Won),()=>t+=100,false);
 },e=>restarts++);
 Check(restarts==2&&count==3&&t==2600,"late result");
 t=0;PollResult(()=>t,()=>null,()=>t+=100,false);Check(t==30000,"missing");
 bool cancelled=false;t=0;
 try{PollResult(()=>t,()=>{if(t==300)throw new OperationCanceledException();return null;},()=>t+=100,false);}catch(OperationCanceledException){cancelled=true;}
 Check(cancelled&&t==300,"cancel");
 Console.WriteLine("delayed loss, win, timeout, cancel PASS");
 }
 static void Play(char mode,bool fresh){lastMove="尚未点击";guessCount=0; Check(GetWindowRect(hwnd,out box),"无法读取窗口位置");
  Console.WriteLine("窗口 {0} × {1}",box.R-box.L,box.B-box.T);
 Init(30,16);
 int width=box.R-box.L,height=box.B-box.T;
 Locate(Grab(box.L,box.T,width,height),width,height);
 Console.WriteLine("已定位棋盘 {0} × {1}",bw,bh); if(mode=='3'){
 var view=Frame();
 for(int r=0;r<H;r++) Console.WriteLine(string.Concat(view.Skip(r*W).Take(W).Select(n=>n==-1?".":n<0?"?":n.ToString())));
 Console.WriteLine("已识别 {0} 个已开格，{1} 个未开格，{2} 个不确定。",view.Count(Opened),view.Count(n=>n==-1),view.Count(n=>n==-9));return;
 }
   if(fresh){
 Console.WriteLine("等待新局动画结束。");
 var ready=Stopwatch.StartNew();int consecutive=0;
 while(consecutive<3){
 Stable();
 Check(ready.ElapsedMilliseconds<15000,"新局尚未就绪，未点击。");
 Thread.Sleep(120);
 consecutive=Frame().All(x=>x==-1)?consecutive+1:0;
 }
 Console.WriteLine("新棋盘已确认。");
 }int[] old=null,last=null;int step=0;
 var readTime=new Stopwatch();var solveTime=new Stopwatch();var clickTime=new Stopwatch();
 try{while(step<720){
 Stable();
 readTime.Start();var v=Update(old,last);
  readTime.Stop();
 if(old==null){
 int open=v.Count(Opened);
 Console.WriteLine(open>0?"已接手当前棋局，已展开 "+open+" 格，剩余安全格约 "+Math.Max(0,381-open)+" 格。":"开始新局。");
 Check(open<=381,"已开格数异常，请检查窗口或主题。");
 }
 if(old!=null)Console.WriteLine("已确认展开 {0} 格，本轮新增 {1} 格",v.Count(Opened),v.Count(Opened)-old.Count(Opened));solveTime.Start();int[] batch;decision=v.All(n=>n==-1)?"开局":"逻辑推定";
 try{try{batch=BeforeClick(v,mode,Frame,()=>Thread.Sleep(65));}catch(Contradiction e){batch=Recheck(v,e,mode);}}catch{
 Console.WriteLine("识别结果（点为未开，0 为空白）");
 for(int row=0;row<H;row++)Console.WriteLine("{0,2}  {1}",row+1,string.Concat(v.Skip(row*W).Take(W).Select(n=>n==-4?"?":n<0?".":n.ToString())));
 throw;
 }
 solveTime.Stop();clickTime.Start();if(batch.Length==0){Console.WriteLine(autoMode?"没有可继续确定的安全格，等待结算窗口。":"没有可继续确定的安全格，已停止。");return;}
 batch=batch.Take(step<3?1:6).ToArray();
 foreach(int i in batch){
  if(TileAt(i)!=-1){Console.WriteLine("目标格已变化，重新读盘。");break;}
 ClickCell(i,0);step++;
 if(TileAt(i)<0){Thread.Sleep(45);if(TileAt(i)<0){Console.WriteLine("等待确认 "+Cell(i));break;}}
 }
 old=v;last=batch;Thread.Sleep(step==1?230:40);clickTime.Stop();
 } }finally{
 Console.WriteLine("首轮及后续常规点击共 {0} 次（不含重试） | 读盘 {1} ms 推理 {2} ms 点击 {3} ms",step,readTime.ElapsedMilliseconds,solveTime.ElapsedMilliseconds,clickTime.ElapsedMilliseconds);
 }
 }
 static void Replay(){
 Init(30,16);
 int[] v=all.Select(i=>-1).ToArray();
 string[] rows={"0001","0001","0124","12"};
 for(int y=0;y<4;y++)for(int x=0;x<rows[y].Length;x++)v[y*30+x]=rows[y][x]-48;
 v[63]=1;bool failed=false;
 try{Solve(v);}catch(Exception){failed=true;}
 Check(failed,"false 1");
 v[63]=4;var d=Solve(v);Check(d[92]==-2&&d[93]==-2,"mine pair");Console.WriteLine("14-cell replay PASS");
 string[] four={"...............","........####...","........####...",".......#####...","......######...","......######...",".....###.###...","....###..###...","....##...###...","...##########..","...##########..",".........###...",".........###...",".........###...","..............."};
 for(int shift=-1;shift<=1;shift++){
 var p=Enumerable.Repeat(0xe1edf5,400).ToArray();
 for(int y=0;y<15;y++)for(int x=0;x<15;x++)if(four[y][x]=='#')p[(y+3+shift)*20+x+3]=0x403fba;
 Check(Decode(p,20,10,10)==4,"shape");
 }
 Console.WriteLine("blue shape PASS");
 }
 static void Replay66(){
 Init(30,16);var v=all.Select(i=>-1).ToArray();
 string[] rows={"001","001..5","00123..3111111","11101221000002","..100001121212",".3101112",".2002",".1002",".22121","....1"};
 for(int y=0;y<rows.Length;y++)for(int x=0;x<rows[y].Length;x++)if(rows[y][x]!='.')v[y*W+x]=rows[y][x]-48;
 Check(v.Count(Opened)==66,"count");
 v[35]=3;
 try{Solve(v);Console.WriteLine("no conflict");}catch(Exception e){Console.WriteLine(e.Message);}
 v[35]=5;
 Console.WriteLine("66 cells safe batch "+Batch(v,false).Length);
 string[][] masks={new[]{".....######....",".....######....",".....####......",".....##........","....###........","....#####......",".....######....","........###....",".........###...",".........###...","....#...###....","....#######....",".......###....."},new[]{"....######.....","....#######....",".....#..###....","........###....","........####...",".......####....",".....######....",".....######....",".........##....",".........##....",".........##....",".....######....","....#######...."}};
 foreach(var mask in masks)for(int offset=-1;offset<=1;offset++){
 var p=Enumerable.Repeat(0xe1edf5,400).ToArray();
 for(int j=0;j<13;j++)for(int k=0;k<15;k++)if(mask[j][k]=='#')p[(j+4+offset)*20+3+k]=0xa32630;
 Check(Decode(p,20,10,10)==(mask==masks[0]?5:3),"red "+offset);
 }
 Console.WriteLine("red shapes PASS");
 }
  static void TestPartial(){
 Init(30,16);var v=all.Select(i=>-1).ToArray();
 v[0]=0;v[11]=-9;long tick=0;
 var result=Confirm(null,null,()=>v,(i,n)=>{throw new Exception("click");},()=>tick,()=>tick+=40,false);
 var a=Plan(result,true);
 Check(a.Length==3&&!a.Contains(11),"partial");
 v[1]=-9;Check(Plan(v,true).Length==2,"skip");
 v[0]=1;Check(Plan(v,true).Length==0,"guess");
 Console.WriteLine("partial scan PASS");
 }
  class NoCandidate:Exception{public NoCandidate():base("复核后没有可选格，返回菜单。"){} } class Contradiction:Exception{public Contradiction(string m):base(m){}}
 static int[] Consensus(int[] v,bool log){
 var raw=v.Select(x=>x==-9?-1:x).ToArray();
 var common=new HashSet<int>(all.Where(i=>v[i]==-1));
 var candidates=new List<int>();
 var watch=Stopwatch.StartNew();
 foreach(int i in all.Where(i=>raw[i]>=0&&(raw[i]>0||near[i].Any(j=>raw[j]<0)))){
 if(log){Stable();Check(watch.ElapsedMilliseconds<5000,"冲突排查超时，未点击。");}
 var copy=(int[])raw.Clone();copy[i]=-4;
 int[] d;
 try{d=Solve(copy);}catch(Contradiction){continue;}
 candidates.Add(i);
 common.RemoveWhere(j=>d[j]!=-3);
 if(common.Count==0)break;
 }
 if(log)Console.WriteLine("单格排查：{0} 个候选，{1} 个共同安全格。",candidates.Count,common.Count);
 if(log&&candidates.Count>0&&candidates.Count<=6)Console.WriteLine("待核对："+string.Join("、",candidates.Select(Cell)));
 return common.Count==0||candidates.Count==0?new int[0]:common.OrderBy(i=>i).Take(6).ToArray();
 }
  static int[] Resolve(int[] v,bool risk,bool log){
 if(!risk)return Consensus(v,log);
 var raw=v.Select(x=>x==-9?-1:x).ToArray();
 var hidden=all.Where(i=>v[i]==-1).ToArray();
 if(hidden.Length==0||v.Count(Opened)>=381||v.Count(x=>x==-9)>8)return new int[0];
 // An opened clue surrounded by opened cells cannot constrain any more moves.
 foreach(int i in all)if(raw[i]>0&&!near[i].Any(j=>raw[j]==-1))raw[i]=-4;
 int[] mines=new int[v.Length],safe=new int[v.Length];int cases=0;
 var timer=Stopwatch.StartNew();
 foreach(int skip in new[]{-1}.Concat(all.Where(i=>raw[i]>=0&&near[i].Any(j=>raw[j]==-1)))){
 if(log){Stable();if(timer.ElapsedMilliseconds>4500)break;}
 int[] trial=(int[])raw.Clone();if(skip>=0)trial[skip]=-4;
 int[] d;try{d=Solve(trial);int proved=Choose(trial,false,v,d);if(proved>=0)d[proved]=-3;}catch(Contradiction){continue;}
 cases++;
 foreach(int j in hidden){if(d[j]==-2)mines[j]++;else if(d[j]==-3)safe[j]++;}
 if(skip<0)break;
 }
 if(cases>0){
 var sure=hidden.Where(i=>safe[i]==cases).Take(6).ToArray();
 if(sure.Length>0&&timer.ElapsedMilliseconds<=4500)return sure;
 }
 // Estimate local pressure, ignoring impossible numbers. Do not click a forced mine.
 var available=new List<int>();var score=new double[v.Length];
 foreach(int j in hidden){
 if(cases>0&&mines[j]==cases)continue;
 double sum=0;int count=0;bool forced=false;
 foreach(int i in near[j])if(raw[i]>=0){
 int n=near[i].Count(k=>raw[k]==-1);
 if(raw[i]>n)continue;
 if(raw[i]==n&&cases==0)forced=true;
 sum+=(double)raw[i]/n;count++;
 }
 if(forced)continue;
 double local=count==0?0.21:sum/count;
 score[j]=cases==0?local:(mines[j]+local*(cases-mines[j]-safe[j]))/cases;
 available.Add(j);
 }
 if(available.Count==0)return new int[0];
 int pick=available.OrderBy(j=>score[j]).ThenBy(j=>near[j].Length).ThenBy(j=>rand.Next()).First();
 decision="冲突后猜雷";if(log)Console.WriteLine("复核后没有共同安全格，尝试 {0}，本次可能踩雷。",Cell(pick));
 return new[]{pick};
 }
 static void ConflictTests(){
 Init(30,16);
 var v=all.Select(i=>-1).ToArray();
 v[0]=1;v[1]=2;v[2]=-4;v[32]=-4;
 v[479]=-9;
 Check(Resolve(v,false,false).Length==0,"safe-only conflict");
 var p=Resolve(v,true,false);
 Check(p.Length==1&&v[p[0]]==-1&&p[0]!=30&&p[0]!=31,"guess after conflict");
 v[479]=4;v[478]=4;
 p=Resolve(v,true,false);
 Check(p.Length==1&&v[p[0]]==-1,"multi conflict");
 Console.WriteLine("conflict guess, multiple conflicts, safe-only PASS");
 }
 static int[] MergeFrames(int[] prior,int[] a,int[] b,int[] c){
 var merged=new int[prior.Length];int noisy=0,changes=0;
 foreach(int i in all){
 int x=a[i],y=b[i],z=c[i];
 if(Opened(prior[i])&&(x==-1||y==-1||z==-1))return null;
 if(x==y&&y==z){
 merged[i]=z;
 if(prior[i]>=0&&z>=0&&prior[i]!=z)changes++;
 if(z==-9)noisy++;
 }else{
 if(x==-1||y==-1||z==-1){
 // Wait for a reveal to finish. An isolated unknown is never clicked.
 if(Opened(x)||Opened(y)||Opened(z))return null;
 merged[i]=-9;
 }else merged[i]=Opened(prior[i])|| (Opened(x)&&Opened(y)&&Opened(z))?-4:-9;
 noisy++;
 }
 }
 if(noisy>8||changes>8||merged.Count(Opened)>381)return null;
 if(all.Any(i=>merged[i]==0&&near[i].Any(j=>merged[j]==-1)))return null;
 return merged;
 }
 static bool SameEvidence(int[] v,int[] check,int[] moves){
 if(moves.Any(i=>v[i]!=-1||check[i]!=-1))return false;
 foreach(int i in all){
 if(v[i]==-4){if(check[i]==-1)return false;continue;}
 if(v[i]==-9)continue;
 if(v[i]!=check[i])return false;
 }
 return true;
 }
 static int[] Settle(int[] v,char mode,Func<int[]> frame,Func<long> clock,Action pause,bool live){
 long start=clock();int[] a=null,b=null;
 while(clock()-start<5500){
 pause();var c=frame();
 var merged=a==null?null:MergeFrames(v,a,b,c);
 a=b;b=c;
 if(merged==null)continue;
 int[] moves;
 decision="复核推定";try{moves=ModePlan(merged,mode);}catch(Contradiction){
 moves=Resolve(merged,mode=='4'||mode=='2',live);
 }
 if(!SameEvidence(merged,frame(),moves)){a=null;b=null;continue;}
 if(moves.Length==0&&merged.Count(Opened)<381){
 if(clock()-start<900)continue;
 throw new NoCandidate();
 }
 if(live)Console.WriteLine("复核完成，已展开 {0} 格，暂不采用 {1} 格读数。",merged.Count(Opened),merged.Count(n=>n==-4||n==-9));
 Array.Copy(merged,v,v.Length);
 return moves.Take(1).ToArray();
 }
 throw new Exception("多帧复核仍未稳定，已停止点击。");
 }
 static int[] Recheck(int[] v,Contradiction e,char mode){
 Console.WriteLine(e.Message+"，正在多帧复核。");
 Park();Thread.Sleep(100);var sw=Stopwatch.StartNew();
 return Settle(v,mode,Frame,()=>sw.ElapsedMilliseconds,()=>Thread.Sleep(70),true);
 }
 static void SettleTests(){
 Init(30,16);
 int[] v=all.Select(i=>-1).ToArray();
 int[] nums={0,1,0,2,0,2,0,1,2,2};
 for(int j=0;j<nums.Length;j++)v[j/2*W+j%2]=nums[j];
 v[400]=2;
 long t=0;int calls=0;
 var next=(int[])v.Clone();next[11]=1;
 var picks=Settle(v,'4',()=>{int[] f=(int[])next.Clone();calls++;f[400]=calls%2+1;if(calls==1)f[11]=-1;return f;},()=>t,()=>t+=70,false);
 Check(v[11]==1&&v[400]==-4&&picks.Length==1&&v[picks[0]]==-1,"flicker");
 var changed=(int[])v.Clone();changed[picks[0]]=1;
 Check(!SameEvidence(v,changed,picks),"stale move");
 var empty=all.Select(i=>-1).ToArray();
 Check(MergeFrames(v,empty,empty,empty)==null,"new game");
 var mixed=(int[])v.Clone();mixed[300]=-9;
 Check(MergeFrames(v,v,mixed,v)[300]==-9,"partial");
 Console.WriteLine("late reveal, flicker, final click check, reset, partial PASS");
 }
 static void Replay174(){
 Init(30,16);
 string[] rows={
 "02.20001122..2111100002.201...",
 "03.41001.2.44.22.111102.201...",
 "03..10011323.4.3232.1011113...",
 "13.3100001.22.22.2.3321001..4.",
 ".2122210122111111212..100123..",
 "1112..212.10111122224.2000023.",
 "001.434.42101.11......100112..",
 "00113.4...101122..42..3211..3.",
 "00013..3..20001.3.2112..22.3..",
 "2211.3.23.211111212.11222.1...",
 "..21122..433.322101.10002234.4",
 "..20112.........102220001....3",
 ".4211.2...434.42101.211011223.",
 ".2..34....3.3.2000112.10000011",
 "2423.......331100012.210000000",
 "...22.......1000001..100000000"};
 var v=all.Select(i=>rows[i/W][i%W]=='.'?-1:rows[i/W][i%W]-48).ToArray();
 var d=Solve(v);v[137]=3;
 bool caught=false;try{Solve(v);}catch(Contradiction){caught=true;}
 Check(caught,"injected error");
 var sw=Stopwatch.StartNew();var safe=Consensus(v,false);
 Check(safe.Length>0&&safe.All(i=>d[i]==-3),"consensus");
 Console.WriteLine("174 replay PASS {0} safe in {1} ms",safe.Length,sw.ElapsedMilliseconds);
 }
 static int RecoveryTarget(int[] v,int[] last,int retry){
 if(!v.Any(Opened)||v.Count(i=>i==-9)>8)return -1;
 int[] d;
 try{d=Solve(v.Select(i=>i==-9?-1:i).ToArray());}
 catch(Contradiction){return -1;}
 int[] choices=last.Concat(all).Distinct().Where(i=>v[i]==-1&&d[i]==-3).ToArray();
 return choices.Length==0?-1:choices[retry%choices.Length];
 }
 static void RecoveryTest(){
 Init(30,16);
 var before=all.Select(i=>-1).ToArray();
 int[] first={0,1,0,2,0,2,0,1,2,2};
 for(int i=0;i<10;i++)before[i/2*W+i%2]=first[i];
 foreach(int kind in new[]{0,1,2}){
 var v=(int[])before.Clone();int target=152;long t=0;int sent=0;
 if(kind==0){v[400]=-9;before[400]=-9;}
 if(kind==1){before[400]=3;v[400]=2;}
 if(kind==2){before[400]=-1;v[400]=-9;target=450;}
 var result=Confirm(before,new[]{target},()=>v,(i,n)=>{
 Check(i!=400&&i!=450&&v[i]==-1,"invalid target");
 if(kind!=2)Check(i==152,"missed target");
 sent++;v[i]=1;
 },()=>t,()=>t+=40,false);
 Check(sent==1&&t<1200&&result.Count(Opened)>before.Count(Opened),"recovery");
 }
 var unknown=all.Select(i=>-1).ToArray();unknown[0]=1;unknown[300]=-9;
 Check(RecoveryTarget(unknown,new[]{1},0)==-1,"must not guess");
 Console.WriteLine("missing click, changed clue, alternate safe cell, no guessing PASS");
 }
 static void TestAudit(){
 Init(30,16);var rng=new Random(73);int checkedCells=0;
 for(int round=0;round<500;round++){
 var mines=new HashSet<int>(all.OrderBy(i=>rng.Next()).Take(99));
 var v=all.Select(i=>mines.Contains(i)||rng.Next(4)==0?-1:near[i].Count(mines.Contains)).ToArray();
 for(int k=0;k<6;k++){int j=rng.Next(480);v[j]=v[j]>=0?-4:-9;}
 var batch=ModePlan(v,'1');
 foreach(int i in batch){Check(v[i]==-1&&!mines.Contains(i),"partial unsafe");checkedCells++;}
 }
 Console.WriteLine("500 partial boards PASS, checked "+checkedCells+" safe clicks");
 }
 static void SevenTest(){
 string[] rows={".....########..","....#########..","....#########..",".........####..","..........##...",".........###...",".........###...","........###....","........###....",".......###.....",".......###.....","......####.....","......###......","......###......"};
 for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
 var px=Enumerable.Repeat(0xdde5ed,400).ToArray();
 for(int j=0;j<rows.Length;j++)for(int k=0;k<15;k++)if(rows[j][k]=='#')px[(j+4+dy)*20+k+3+dx]=0xab0606;
 Check(Decode(px,20,10,10)==7,"red seven");
 }
 Console.WriteLine("7 glyph PASS");
 }static void Test(){SevenTest();TestAudit();PriorityTest();SettleTests();ConflictTests();ResumeTests();GuessTest();RecoveryTest();LoopTest();DriftTest();Replay174();TestPartial();for(int dx=-18;dx<=18;dx++)for(int dy=-18;dy<=18;dy++)Check(Central(new PT(),new PT{X=dx,Y=dy},540,288)==(Math.Abs(dx)<=4&&Math.Abs(dy)<=4),"bounds");Console.WriteLine("1369 cursor positions PASS");Replay66();Replay();VisionTest();SizeTest();RetryTest();
 Init(30,16);var v=all.Select(i=>-1).ToArray();
 int[] a={0,1,0,2,0,2,0,1,2,2};for(int j=0;j<10;j++)v[j/2*W+j%2]=a[j];
 var d=Solve(v);Check(new[]{2,92,122,152}.All(i=>d[i]==-3),"opening");
 Init(9,9);var rng=new Random(7);
 for(int k=0;k<300;k++){
 var mines=all.OrderBy(i=>rng.Next()).Take(10).ToArray();
 var visible=all.Select(i=>mines.Contains(i)||rng.Next(4)!=0?-1:near[i].Count(mines.Contains)).ToArray();
 if(visible.All(n=>n<0))continue;
 Check(Batch(visible,false).All(j=>visible[j]<0&&!mines.Contains(j)),"unsafe batch");int pick=Choose(visible,false);
 Check(pick<0||(!mines.Contains(pick)&&visible[pick]<0),"unsafe");
 }
 Init(30,16);
 int games=0,moves=0;var timer=Stopwatch.StartNew();
 for(int round=0;round<20;round++){
 var bombs=new HashSet<int>(all.Where(i=>i!=62&&!near[62].Contains(i)).OrderBy(i=>rng.Next()).Take(99));
 var state=all.Select(i=>-1).ToArray();
 for(int turn=0;turn<480;turn++){
 var batch=Batch(state,false);if(batch.Length==0)break;
 var q=new Queue<int>(batch);
 while(q.Count>0){
 int i=q.Dequeue();if(state[i]>=0)continue;
 Check(!bombs.Contains(i),"unsafe");moves++;
 state[i]=near[i].Count(bombs.Contains);
 if(state[i]==0)foreach(int j in near[i])if(state[j]<0)q.Enqueue(j);
 }
 }
 games++;
 }
 Console.WriteLine("PASS {0} games {1} opened {2}ms",games,moves,timer.ElapsedMilliseconds);
 }
 [MTAThread] static void Main(string[] args){
 if(args.Contains("--bench")){Console.SetOut(System.IO.TextWriter.Null);Benchmark(int.Parse(args[1]),args.Contains("--same"));return;}if(args.Contains("--test")){try{Test();}catch(Exception e){Console.WriteLine(e.Message);Environment.ExitCode=1;}return;}
 SetProcessDPIAware();
  MenuLoop(SelectMode,Run);
 }
}













