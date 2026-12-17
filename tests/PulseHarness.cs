using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
class PulseHarness {
 static object app;
 static Type controller;
 const BindingFlags hidden=BindingFlags.NonPublic|BindingFlags.Instance;
 static void Settle(){
  var frame=new DispatcherFrame();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(380)};
  timer.Tick+=delegate {timer.Stop();frame.Continue=false;};
  timer.Start();Dispatcher.PushFrame(frame);
 }
 static void Call(string name){controller.GetMethod(name,hidden).Invoke(app,null);}
 static object Get(string name){return controller.GetField(name,hidden).GetValue(app);}
 static void Set(string name,object value){controller.GetField(name,hidden).SetValue(app,value);}
 static void Require(bool ok,string reason){if(!ok)throw new Exception(reason);}
 [STAThread] static int Main(){
  try {
   var host=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
   controller=Assembly.LoadFrom(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Helix.exe")).GetType("Helix.Desktop.Services.HelixAppController",true);
   app=Activator.CreateInstance(controller);
   Set("kind","split");Set("hint","Compare windows?");
   Call("ShowPulseCard");
   Window card=(Window)Get("card");
   card.UpdateLayout();
   Require(card.IsVisible && card.ActualHeight>=90,"Native card not visible");
   Call("FoldCard");Settle();Require(card.ActualWidth==278 && card.ActualHeight<90 && (bool)Get("folded"),"Fold failed");Call("MiniCard");Settle();Require(card.ActualWidth==68 && (bool)Get("mini"),"Mini failed");Call("FoldCard");Settle();Require(card.ActualWidth==354 && card.ActualHeight>=90 && !(bool)Get("mini") && !(bool)Get("folded"),"Restore failed");
   Call("DismissOffer");
   dynamic state=controller.GetProperty("State").GetValue(app,null);
   var model=state.GetType().Assembly;
   dynamic fake=Activator.CreateInstance(model.GetType("Helix.Core.Models.LinkResource"));
   fake.Title="Antigravity";fake.Path=@"Z:\Helix-Fake\Antigravity.exe";
   state.Resources.Clear();state.Resources.Add(fake);
   state.Config.Endpoint="";
   var submit=controller.GetMethod("HandleWebMessageAsync");
   var offline=(System.Threading.Tasks.Task)submit.Invoke(app,new object[]{"{\"action\":\"submitInput\",\"text\":\"我不要打开antigravity\"}","gate"});
   Require(offline.IsCompleted && !offline.IsFaulted && state.PulseHistory.Count==0 && state.RecentActionRuns.Count==0,"Offline instruction was routed to Action");
   dynamic proposal=controller.GetMethod("Propose",hidden).Invoke(app,new object[]{"Antigravity",false,"",(string)state.ActiveSessionId,false});
   Require(proposal.Actions.Count==2 && fake.UsageCount==0 && state.PulseHistory.Count==0,"Proposal must never execute");
   var key=(string)proposal.Actions[0].Target;
   var decide=controller.GetMethod("DecideProposal",hidden);
   decide.Invoke(app,new object[]{key,false});decide.Invoke(app,new object[]{key,true});
   Require(fake.UsageCount==0 && state.PulseHistory.Count==1,"Rejected proposals must not replay");
   dynamic qq=Activator.CreateInstance(model.GetType("Helix.Core.Models.LinkResource"));
   qq.Title="Tencent QQ";qq.Path=@"Z:\Test\QQNT.exe";
   dynamic link=Activator.CreateInstance(model.GetType("Helix.Core.Models.LinkResource"));
   link.Title="QQ";link.Path=@"Z:\Test\QQ.lnk";
   var propose=controller.GetMethod("Propose",hidden);
   state.Resources.Add(qq);state.Resources.Add(link);
   object[] qargs=new object[]{"qq",false,"",(string)state.ActiveSessionId,false};
   dynamic choice=propose.Invoke(app,qargs);
   Require(choice.Actions.Count==3 && choice.Actions[0].Type=="open_resource","Choose QQ explicitly");
   link.ShareWithAi=false;
   dynamic one=propose.Invoke(app,qargs);
   Require(one.Actions.Count==2 && one.Actions[0].Type=="confirm_prime","Alias QQ with one usable path");
   qq.OwnedOrAvailable=false;
   dynamic none=propose.Invoke(app,qargs);
   Require(none.Actions.Count==1 && none.Actions[0].Type=="manage_resources","No QQ permission");
   Console.WriteLine("QQ resolution PASS");
   state.Config.PulseEnabled=true;state.Config.AiProactiveEnabled=true;state.Config.ShareActivityWithAi=true;
   state.SenseCalls=0;
   for(int i=0;i<21;i++)Require((bool)controller.GetMethod("ReserveSense",hidden).Invoke(app,null)==(i<20),"Daily background quota");
   state.Config.PulseEnabled=false;
   Console.WriteLine("Prime offline, proposal, replay and budget PASS");
   Require(Get("card")==null && state.Config.PulseSkips["split"]==1,"Reject failed");
   Set("pendingBatch",new List<string>{"test-placeholder"});
   Call("ShowPulseCard"); Call("RunBatch");Call("PauseBatch");
   var frame=new DispatcherFrame();
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1350)};
   timer.Tick+=delegate{frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);timer.Stop();
   Require((bool)Get("paused") && (bool)Get("queued") && ((List<string>)Get("steps")).Count==0,"Pause failed");
   Call("PauseBatch");Call("StopBatch");
   Require(!(bool)Get("queued") && !(bool)Get("paused"),"Stop failed");
   string add = "{\"action\":\"synapse\",\"op\":\"add\",\"text\":\"No launch\"}";
   int count=state.SynapseTasks.Count;
   for(int n=0;n<2;n++) ((System.Threading.Tasks.Task)submit.Invoke(app,new object[]{add,"gate"})).GetAwaiter().GetResult();
   Require(state.SynapseTasks.Count==count+1 && fake.UsageCount==0,"Synapse deduplication and isolation");
   string packet="line 1\n\u4e2d\u6587 \\"+"\\\"quoted\\\" & | test";
   var run=controller.GetMethod("RunAgy",BindingFlags.NonPublic|BindingFlags.Static);
   string agent=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TestAgent.exe");
   var work=(System.Threading.Tasks.Task<string>)run.Invoke(null,new object[]{agent,packet,System.Threading.CancellationToken.None});
   Require(work.Wait(10000)&&work.Result==packet,"CLI packet integrity");
   Console.WriteLine("Mock CLI round trip PASS");
   Console.WriteLine("Pulse WPF smoke PASS");return 0;
  } catch(Exception ex){Console.WriteLine(ex);return 1;}
  finally {if(app!=null)((IDisposable)app).Dispose();}
 }
}
