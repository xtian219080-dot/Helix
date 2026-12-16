using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
class PulseHarness {
 static object app;
 static Type controller;
 const BindingFlags hidden=BindingFlags.NonPublic|BindingFlags.Instance;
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
   Call("FoldCard");Require((bool)Get("folded"),"Fold failed");Call("FoldCard");
   Call("DismissOffer");
   dynamic state=controller.GetProperty("State").GetValue(app,null);
   Require(Get("card")==null && state.Config.PulseSkips["split"]==1,"Reject failed");
   Set("pendingBatch",new List<string>{"test-placeholder"});
   Call("ShowPulseCard"); Call("RunBatch");Call("PauseBatch");
   var frame=new DispatcherFrame();
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1350)};
   timer.Tick+=delegate{frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);timer.Stop();
   Require((bool)Get("paused") && (bool)Get("queued") && ((List<string>)Get("steps")).Count==0,"Pause failed");
   Call("PauseBatch");Call("StopBatch");
   Require(!(bool)Get("queued") && !(bool)Get("paused"),"Stop failed");
   Console.WriteLine("Pulse WPF smoke PASS");return 0;
  } catch(Exception ex){Console.WriteLine(ex);return 1;}
  finally {if(app!=null)((IDisposable)app).Dispose();}
 }
}
