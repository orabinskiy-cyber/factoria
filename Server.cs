using System;
using System.IO;
using System.Net;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class MainForm {
 const string ServerUrl="https://lgbmydngxrhmxgnidfqe.supabase.co";
 const string PublicKey="sb_publishable_i1y4XpexKpF7vW0DfJ-AYA_JNzSYLtM";
 const string AppVersion="2.13.8";
 Timer updateTimer=new Timer(); bool updateBusy; string updateState="not_checked";

 const string ReleaseRoot="https://github.com/orabinskiy-cyber/factoria/releases/download/";
 string stagedFile, stagedVersion, stagedHash;
 DateTime stagedAt;
 static string Digest(Stream input){
   using(var sha=System.Security.Cryptography.SHA256.Create())
     return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
 }
 static string DownloadSetup(string version,string expected){
   if(!System.Text.RegularExpressions.Regex.IsMatch(expected,@"\Asha256:[a-f0-9]{64}\z"))throw new InvalidDataException();
   string folder=Path.GetDirectoryName(Application.ExecutablePath);
   string path=Path.Combine(folder,"update-"+Guid.NewGuid().ToString("N")+".exe");
   try{
     Uri uri=new Uri(ReleaseRoot+"v"+version+"/Factoria_Setup.exe");
     for(int hop=0;hop<4;hop++){
       if(uri.Scheme!="https"||!uri.IsDefaultPort||(uri.Host!="github.com"&&uri.Host!="release-assets.githubusercontent.com"&&uri.Host!="objects.githubusercontent.com"))throw new InvalidDataException();
       var req=(HttpWebRequest)WebRequest.Create(uri);
       req.UserAgent="Factoria/"+AppVersion;req.AllowAutoRedirect=false;req.Timeout=30000;req.ReadWriteTimeout=30000;
       using(var response=(HttpWebResponse)req.GetResponse()){
         if((int)response.StatusCode>=300&&(int)response.StatusCode<400){uri=new Uri(uri,response.Headers["Location"]);continue;}
         if(response.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException();
         using(var source=response.GetResponseStream())
         using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
           byte[] buffer=new byte[65536];int n;
           while((n=source.Read(buffer,0,buffer.Length))>0){
             if(file.Length+n>33554432)throw new InvalidDataException();
             file.Write(buffer,0,n);
           }
           file.Position=0;
           if("sha256:"+Digest(file)!=expected)throw new InvalidDataException();
         }
         return path;
       }
     }
     throw new InvalidDataException();
   }catch{RemoveStage(path);throw;}
 }
 static void RemoveStage(string path){try{if(path!=null)File.Delete(path);}catch{}}
 void ApplyWhenClear(){
   if(stagedFile==null||quitting||updateBusy||active!="N"||soundTimer.Enabled||!Enabled||Application.OpenForms.Count!=1||pollPending)return;
   if((DateTime.UtcNow-stagedAt).TotalMinutes>10){RemoveStage(stagedFile);stagedFile=null;return;}
   string path=stagedFile;stagedFile=null;
   try{
     using(var file=File.OpenRead(path)){
       if("sha256:"+Digest(file)!=stagedHash)throw new InvalidDataException();
       var start=new System.Diagnostics.ProcessStartInfo(path,"--update "+System.Diagnostics.Process.GetCurrentProcess().Id+" "+stagedVersion+(Visible?"":" --hidden"));
       start.UseShellExecute=false;
       if(System.Diagnostics.Process.Start(start)==null)throw new IOException();
     }
     quitting=true;Close();
   }catch{RemoveStage(path);updateState="install_failed";Log("Не вдалося запустити оновлення");}
 }
 async Task CheckRelease(){if(updateBusy||quitting||deviceId=="")return;RemoveStage(stagedFile);stagedFile=null;updateBusy=true;try{string id=deviceId,secret=deviceSecret;updateState=await Task.Run(()=>{string channel=Rpc("device_update_channel",new {p_device_id=id,p_token=secret}) as string;if(channel!="test"&&channel!="stable")return "channel_denied";var req=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/orabinskiy-cyber/factoria/releases?per_page=30");req.UserAgent="Factoria/"+AppVersion;req.Timeout=10000;req.ReadWriteTimeout=10000;req.AllowAutoRedirect=false;using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream())){var data=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(reader.ReadToEnd());Version best=new Version(AppVersion);Dictionary<string,object> selected=null;foreach(var release in data){if(Convert.ToBoolean(release["draft"])||(channel=="stable"&&Convert.ToBoolean(release["prerelease"])))continue;Version v;if(Version.TryParse(Convert.ToString(release["tag_name"]).TrimStart('v'),out v)&&v>best){
          best=v;selected=release;
        }}
        if(selected==null)return "current";
        string version=best.ToString();
        string folder=Path.GetDirectoryName(Application.ExecutablePath);
        if(!String.Equals(Application.ExecutablePath,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","AirAlert","Factoria.exe"),StringComparison.OrdinalIgnoreCase))return "available:"+version;
        if(File.Exists(Path.Combine(folder,"failed-"+version+".txt")))return "rollback:"+version;
        foreach(Dictionary<string,object> asset in (System.Collections.IEnumerable)selected["assets"]){
          if(Convert.ToString(asset["name"])!="Factoria_Setup.exe")continue;
          object digest;
          if(!asset.TryGetValue("digest",out digest)||digest==null)return "missing_sha256";
          string hash=Convert.ToString(digest);
          string path=DownloadSetup(version,hash);
          stagedVersion=version;stagedHash=hash;stagedAt=DateTime.UtcNow;stagedFile=path;
          return "ready:"+version;
        }
        return "missing_setup";
      }});if(stagedFile!=null){if(quitting)RemoveStage(stagedFile);else Poll();}}catch(WebException ex){var response=ex.Response as HttpWebResponse;updateState=response!=null&&response.StatusCode==HttpStatusCode.NotFound?"no_public_release":"check_failed";if(response!=null)response.Dispose();}catch{updateState="check_failed";}finally{updateBusy=false;}}
 Timer serverTimer=new Timer(); bool serverBusy; string deviceId="", deviceSecret="", serverState="Не активовано", confirmedAt="";
 string ServerFile {get{return Path.Combine(dir,"server-device.dat");}}
 void InitServer(){try{var a=Unprotect(File.ReadAllText(ServerFile)).Split('|');deviceId=a[0];deviceSecret=a[1];}catch{deviceId="";deviceSecret="";}try{confirmedAt=File.ReadAllText(Path.Combine(dir,"lightbox-time.txt"));}catch{} serverTimer.Interval=300000;serverTimer.Tick+=async(s,e)=>await SendStatus();serverTimer.Start();updateTimer.Interval=900000;updateTimer.Tick+=async(s,e)=>await CheckRelease();updateTimer.Start();Shown+=async(s,e)=>{await CheckRelease();await SendStatus();};}
 static object Rpc(string name,object args){var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();var req=(HttpWebRequest)WebRequest.Create(ServerUrl+"/rest/v1/rpc/"+name);req.Method="POST";req.AllowAutoRedirect=false;req.Timeout=10000;req.ReadWriteTimeout=10000;req.ContentType="application/json";req.Headers["apikey"]=PublicKey;var bytes=Encoding.UTF8.GetBytes(serializer.Serialize(args));req.ContentLength=bytes.Length;using(var st=req.GetRequestStream())st.Write(bytes,0,bytes.Length);using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream()))return serializer.DeserializeObject(reader.ReadToEnd());}
 void RecordLightbox(){confirmedAt=DateTime.UtcNow.ToString("o");try{File.WriteAllText(Path.Combine(dir,"lightbox-time.txt"),confirmedAt);}catch{Log("Не вдалося зберегти час лайтбокса");}var ignored=SendStatus();}
 async Task SendStatus(){if(serverBusy||deviceId==""||quitting)return;serverBusy=true;try{var sunset=Sunset(DateTime.Now);var args=new {p_device_id=deviceId,p_token=deviceSecret,p_version=AppVersion,p_alert_status=uncertain?"unknown":active??"unknown",p_api_status=uncertain?"unknown":"ok",p_update_status=updateState,p_enabled=cfg.LightboxEnabled,p_sunset=sunset.HasValue? sunset.Value.ToUniversalTime().ToString("o"):null,p_reminder=sunset.HasValue? sunset.Value.AddMinutes(-cfg.LightboxLead).ToUniversalTime().ToString("o"):null,p_confirmed=String.IsNullOrEmpty(confirmedAt)?null:confirmedAt,p_autostart=cfg.Auto};var result=await Task.Run(()=>Rpc("device_status_v2",args));serverState=object.Equals(result,true)?"Онлайн • "+DateTime.Now.ToString("HH:mm:ss"):"Доступ відхилено";}catch{serverState="Немає зв’язку з сервером";}finally{serverBusy=false;}}

 const string RepoApi="repos/orabinskiy-cyber/factoria/releases";
 bool TestDevice(){
   return deviceId!="" && "test"==(Rpc("device_update_channel",new {p_device_id=deviceId,p_token=deviceSecret}) as string);
 }
 static string CandidateId(){
   var req=(HttpWebRequest)WebRequest.Create("https://api.github.com/"+RepoApi+"?per_page=100");
   req.UserAgent="Factoria/"+AppVersion;req.Timeout=12000;req.ReadWriteTimeout=12000;req.AllowAutoRedirect=false;
   using(var r=req.GetResponse())using(var reader=new StreamReader(r.GetResponseStream())){
     var releases=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(reader.ReadToEnd());
     string found=null;
     foreach(var item in releases){
       if(Convert.ToBoolean(item["draft"]))continue;
       string tag=Convert.ToString(item["tag_name"]);
       Version v;
       if(Version.TryParse(tag.TrimStart('v'),out v)&&v>new Version(AppVersion))return null;
       if(tag!="v"+AppVersion||!Convert.ToBoolean(item["prerelease"]))continue;
       foreach(Dictionary<string,object> asset in (System.Collections.IEnumerable)item["assets"]){
         if(Convert.ToString(asset["name"])=="Factoria_Setup.exe"&&Convert.ToString(asset["state"])=="uploaded"&&asset.ContainsKey("digest")&&Convert.ToString(asset["digest"]).StartsWith("sha256:"))
           found=Convert.ToInt64(item["id"]).ToString(System.Globalization.CultureInfo.InvariantCulture);
       }
     }
     return found;
   }
 }
 static Dictionary<string,object> OwnerApi(string args){
   string gh=Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432")??Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"GitHub CLI","gh.exe");
   if(!File.Exists(gh))throw new InvalidOperationException("Встановіть GitHub CLI та виконайте gh auth login у терміналі.");
   var psi=new System.Diagnostics.ProcessStartInfo(gh,"api --hostname github.com "+args);
   psi.UseShellExecute=false;psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;psi.CreateNoWindow=true;
   psi.WorkingDirectory=Path.GetDirectoryName(gh);
   psi.EnvironmentVariables["GH_PROMPT_DISABLED"]="1";
   psi.EnvironmentVariables.Remove("GH_TOKEN");psi.EnvironmentVariables.Remove("GITHUB_TOKEN");
   using(var proc=System.Diagnostics.Process.Start(psi)){
     var output=proc.StandardOutput.ReadToEndAsync();var errors=proc.StandardError.ReadToEndAsync();
     if(!proc.WaitForExit(30000)){proc.Kill();throw new IOException();}
     if(proc.ExitCode!=0)throw new InvalidOperationException("Перевірте доступ GitHub CLI через gh auth status та стан релізу на GitHub.");
     return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(output.Result);
   }
 }
 void PublishTest(Form dialog,TableLayoutPanel panel){
   string releaseId=null;
   var publish=B("Підтверджую — опублікувати для всіх",()=>{});
   publish.Visible=false;panel.Controls.Add(publish);
   dialog.Shown+=async(sender,ev)=>{
     try{
       releaseId=await Task.Run(()=>TestDevice()?CandidateId():null);
       if(!dialog.IsDisposed&&releaseId!=null)publish.Visible=true;
     }catch{Log("Не вдалося перевірити доступ до публікації");}
   };
   publish.Click+=async(sender,ev)=>{
     if(releaseId==null||!publish.Enabled)return;
     if(MessageBox.Show(dialog,"Опублікувати Factoria "+AppVersion+" для ВСІХ локацій? Після перевірки оновлень комп’ютери STABLE зможуть встановити її автоматично.","Підтвердження публікації",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     publish.Enabled=false;
     string notice;
     try{
       await Task.Run(()=>{
         if(!TestDevice()||CandidateId()!=releaseId)throw new InvalidOperationException("Перевірте тестовий канал і версію релізу.");
         if(!String.Equals(Convert.ToString(OwnerApi("user")["login"]),"orabinskiy-cyber",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Увійдіть у GitHub CLI як власник репозиторію.");
         string endpoint=RepoApi+"/"+releaseId;
         var before=OwnerApi(endpoint);
         if(Convert.ToBoolean(before["draft"])||!Convert.ToBoolean(before["prerelease"])||Convert.ToString(before["tag_name"])!="v"+AppVersion)throw new InvalidOperationException("Стан релізу змінився.");
         var after=OwnerApi("--method PATCH "+endpoint+" -F prerelease=false");
         if(Convert.ToBoolean(after["draft"])||Convert.ToBoolean(after["prerelease"])||Convert.ToString(after["tag_name"])!="v"+AppVersion)throw new IOException();
       });
       releaseId=null;notice="Factoria "+AppVersion+" опубліковано для всіх локацій.";
     }catch(InvalidOperationException ex){notice=ex.Message;}
     catch{notice="Результат не підтверджено. Перевірте статус релізу на GitHub.";}
     if(!dialog.IsDisposed){publish.Visible=releaseId!=null;publish.Enabled=true;MessageBox.Show(dialog,notice,"Factoria");}
     else if(!quitting)MessageBox.Show(notice,"Factoria");
   };
 }
 void OpenServer(){using(var f=new Form{Text="Factoria — Сервер",Width=560,Height=405,AutoScroll=true,StartPosition=FormStartPosition.CenterParent,BackColor=BackColor,ForeColor=ForeColor,Font=Font}){var p=Stack(BackColor,18);f.Controls.Add(p);var info=L(serverState);p.Controls.Add(info);p.Controls.Add(L("Код активації (одноразовий)"));var code=new TextBox{Width=450,UseSystemPasswordChar=true,Enabled=deviceId==""};p.Controls.Add(code);var activate=new Button{Text="Активувати",AutoSize=true,Enabled=deviceId==""};p.Controls.Add(activate);activate.Click+=async(s,e)=>{if(serverBusy)return;string value=code.Text.Trim();if(value.Length!=32){info.Text="Введіть 32-символьний код";return;}serverBusy=true;activate.Enabled=false;try{var result=(Dictionary<string,object>)await Task.Run(()=>Rpc("activate_device",new {p_code=value,p_computer_name=Environment.MachineName,p_version=AppVersion}));string id=(string)result["device_id"],secret=(string)result["device_token"];File.WriteAllText(ServerFile,Protect(id+"|"+secret));deviceId=id;deviceSecret=secret;code.Clear();code.Enabled=false;info.Text="Активовано";}catch{info.Text="Помилка активації або збереження. Перевірте код та зв’язок.";}finally{serverBusy=false;activate.Enabled=deviceId=="";}await SendStatus();if(!f.IsDisposed)info.Text=serverState;};p.Controls.Add(B("Перевірити зв’язок",async()=>{await SendStatus();if(!f.IsDisposed)info.Text=serverState;}));p.Controls.Add(B("Перевірити оновлення",async()=>{await CheckRelease();if(!f.IsDisposed)info.Text="Версія "+AppVersion+" | "+(updateState.StartsWith("ready:")?"Завантажено "+updateState.Substring(6)+". Закрийте вікно сервера для оновлення після відбою.":updateState);}));PublishTest(f,p);f.ShowDialog(this);}}
}
