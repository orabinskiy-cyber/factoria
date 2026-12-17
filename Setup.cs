using System; using System.Linq; using System.IO; using System.Reflection; using System.Windows.Forms; using System.Diagnostics; using Microsoft.Win32;
class Setup {
 static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","AirAlert");

 static void Update(string[] args){
   string exe=Path.Combine(dir,"Factoria.exe"),backup=exe+".previous",next=exe+".next";
   string version=new Version(args[2]).ToString();
   if(!String.Equals(Path.GetDirectoryName(Application.ExecutablePath),dir,StringComparison.OrdinalIgnoreCase)||!File.Exists(exe))return;
   try{
     using(var parent=Process.GetProcessById(int.Parse(args[1]))){
       if(!parent.WaitForExit(30000))return;
     }
   }catch(ArgumentException){}
   bool swapped=false;
   string flags=Array.IndexOf(args,"--hidden")>=0?"--hidden ":"";
   Process child=null;
   try{
     using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Factoria.exe"))
     using(var output=File.Create(next)){source.CopyTo(output);output.Flush(true);}
     File.Replace(next,exe,backup);swapped=true;
     string key="Local\\FactoriaReady"+Guid.NewGuid().ToString("N");
     using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,key)){
       child=Process.Start(exe,flags+"--ready "+key+" "+version);
       for(int i=0;i<90;i++){
         if(child.HasExited)break;
         if(ready.WaitOne(500)&&!child.WaitForExit(3000)){
           try{using(var reg=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AirAlertCS",true))if(reg!=null)reg.SetValue("DisplayVersion",version);}catch{}
           return;
         }
       }
     }
     throw new IOException("Startup failed");
   }catch(Exception error){
     try{File.WriteAllText(Path.Combine(dir,"failed-"+version+".txt"),error.Message);}catch{}
     if(child!=null&&!child.HasExited){child.Kill();child.WaitForExit();}
     if(swapped)File.Replace(backup,exe,null);
     Process.Start(exe,flags);
   }
 }
 [STAThread] static void Main(string[] args){Application.EnableVisualStyles(); try {if(args.Length>=3&&args[0]=="--update"){Update(args);return;}bool remove=Array.IndexOf(args,"--uninstall")>=0; string exe=Path.Combine(dir,"Factoria.exe"); string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Factoria.lnk"); string key=@"Software\Microsoft\Windows\CurrentVersion\Run"; string unkey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\AirAlertCS";
 if(MessageBox.Show(remove?"Видалити Factoria?":"Встановити Factoria для поточного користувача?", "Factoria",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
 foreach(var p in Process.GetProcessesByName("AirAlert").Concat(Process.GetProcessesByName("Factoria"))){try{if(String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase)||String.Equals(p.MainModule.FileName,Path.Combine(dir,"AirAlert.exe"),StringComparison.OrdinalIgnoreCase)){MessageBox.Show("Закрийте Factoria через меню значка біля годинника та повторіть.");return;}}catch{}}
 if(remove){using(var k=Registry.CurrentUser.CreateSubKey(key))k.DeleteValue("AirAlertCS",false); Registry.CurrentUser.DeleteSubKeyTree(unkey,false);if(File.Exists(link))File.Delete(link);if(File.Exists(exe))File.Delete(exe);MessageBox.Show("Програму видалено. Файл видалення та налаштування залишено.");return;}
 Directory.CreateDirectory(dir);using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Factoria.exe"))using(var f=File.Create(exe)){s.CopyTo(f);} string uninstall=Path.Combine(dir,"Uninstall.exe");File.Copy(Application.ExecutablePath,uninstall,true);
 Type t=Type.GetTypeFromProgID("WScript.Shell");object shell=Activator.CreateInstance(t);object shortcut=t.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});Type st=shortcut.GetType();st.InvokeMember("TargetPath",BindingFlags.SetProperty,null,shortcut,new object[]{exe});st.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,shortcut,new object[]{dir});st.InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);
 using(var k=Registry.CurrentUser.CreateSubKey(key))k.SetValue("AirAlertCS","\""+exe+"\" --hidden");using(var k=Registry.CurrentUser.CreateSubKey(unkey)){k.SetValue("DisplayName","Factoria");k.SetValue("DisplayVersion","2.13.8");k.SetValue("UninstallString","\""+uninstall+"\" --uninstall");k.SetValue("NoModify",1);k.SetValue("NoRepair",1);}
 string oldLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Air Alert.lnk"); if(File.Exists(oldLink))File.Delete(oldLink); string oldExe=Path.Combine(dir,"AirAlert.exe"); if(File.Exists(oldExe))File.Delete(oldExe); MessageBox.Show("Factoria встановлено.");Process.Start(exe);
 }catch(Exception e){MessageBox.Show("Помилка: "+e.Message,"Factoria");}}
}
