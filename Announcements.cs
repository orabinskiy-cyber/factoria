using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

partial class MainForm {
 readonly Timer announcementTimer=new Timer();
 bool announcementBusy, confirming;
 Button inboxButton, acknowledge;
 Form inbox;
 ListBox messages;
 TextBox messageText;
 Label inboxStatus;
 string syncState="",lastPopup="",archiveDevice="";
 List<Dictionary<string,object>> unread=new List<Dictionary<string,object>>();
 List<Dictionary<string,object>> archive=new List<Dictionary<string,object>>();
 List<Dictionary<string,object>> displayed=new List<Dictionary<string,object>>();
 string ArchiveFile {get{return Path.Combine(dir,"messages-"+new Guid(deviceId).ToString("N")+".dat");}}
 JavaScriptSerializer InboxJson(){return new JavaScriptSerializer{MaxJsonLength=12000000};}
 void LoadInbox(){
   if(archiveDevice==deviceId)return;
   archiveDevice=deviceId;archive.Clear();unread.Clear();lastPopup="";
   try{if(File.Exists(ArchiveFile))archive=InboxJson().Deserialize<List<Dictionary<string,object>>>(Unprotect(File.ReadAllText(ArchiveFile)))??new List<Dictionary<string,object>>();}
   catch{Log("Не вдалося відкрити архів повідомлень");}
 }
 void SaveInbox(){
   Directory.CreateDirectory(dir);
   string path=ArchiveFile,tmp=path+".tmp";
   File.WriteAllText(tmp,Protect(InboxJson().Serialize(archive)));
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
 }
 void InitAnnouncements(){
   LoadInbox();
   announcementTimer.Interval=15000;
   announcementTimer.Tick+=async(s,e)=>await PollAnnouncements();
   announcementTimer.Start();
   Shown+=async(s,e)=>await PollAnnouncements();
   FormClosed+=(s,e)=>{announcementTimer.Stop();if(inbox!=null)inbox.Close();};
 }
 string MailKey(Dictionary<string,object> row){return row["id"]+":"+row["revision"];}
 string PriorityName(Dictionary<string,object> row){
   string value=(string)row["priority"];
   return value=="urgent"?"Термінове":value=="important"?"Важливе":"Звичайне";
 }
 async Task PollAnnouncements(){
   if(announcementBusy||confirming||quitting)return;
   LoadInbox();
   if(deviceId==""){syncState="Для отримання повідомлень активуйте програму в розділі «Сервер».";RefreshInbox();return;}
   announcementBusy=true;
   try{
     var raw=await Task.Run(()=>Rpc("fetch_announcements",new {p_device_id=deviceId,p_token=deviceSecret}));
     if(quitting||IsDisposed)return;
     var rows=new List<Dictionary<string,object>>();
     foreach(Dictionary<string,object> item in (System.Collections.IEnumerable)raw)rows.Add(item);
     unread=rows;syncState="Оновлено "+DateTime.Now.ToString("HH:mm:ss");
     RefreshInbox();
     if(unread.Count==0){lastPopup="";return;}
     string key=MailKey(unread[0]);
     if(lastPopup!=key){
       lastPopup=key;
       if(inbox==null)OpenInbox();
     }
   }catch{if(!quitting){syncState="Не вдалося оновити повідомлення. Повторимо через 15 с.";RefreshInbox();}}
   finally{announcementBusy=false;if(inbox!=null)ShowSelectedMail(false);}
 }
 void OpenInbox(){
   if(inbox!=null){inbox.WindowState=FormWindowState.Normal;inbox.Activate();return;}
   var f=new Form{Text="Factoria — Повідомлення",ClientSize=new Size(660,510),MinimumSize=new Size(470,420),StartPosition=FormStartPosition.CenterScreen,BackColor=BackColor,ForeColor=ForeColor,Font=Font,Padding=new Padding(16)};
   inbox=f;
   var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5};
   grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   grid.RowStyles.Add(new RowStyle(SizeType.Percent,42));
   grid.RowStyles.Add(new RowStyle(SizeType.Percent,58));
   grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   f.Controls.Add(grid);
   grid.Controls.Add(Heading("Повідомлення",17,ForeColor),0,0);
   messages=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,BackColor=Surface,ForeColor=ForeColor,HorizontalScrollbar=true,BorderStyle=BorderStyle.None};
   grid.Controls.Add(messages,0,1);
   messageText=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Surface,ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle};
   grid.Controls.Add(messageText,0,2);
   var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
   acknowledge=B("Ознайомився",async()=>await ConfirmMail());
   actions.Controls.Add(acknowledge);actions.Controls.Add(B("Оновити",async()=>await PollAnnouncements()));
   grid.Controls.Add(actions,0,3);
   inboxStatus=L("");inboxStatus.ForeColor=Muted;grid.Controls.Add(inboxStatus,0,4);
   messages.SelectedIndexChanged+=(s,e)=>ShowSelectedMail(true);
   f.FormClosed+=(s,e)=>{inbox=null;};
   RefreshInbox();f.Show();
   if(!announcementBusy)f.BeginInvoke(new Action(async()=>await PollAnnouncements()));
 }
 void RefreshInbox(){
   inboxButton.Text="Повідомлення"+(unread.Count==0?"":" ("+unread.Count+")");
   inboxButton.BackColor=unread.Count>0?Color.FromArgb(154,75,9):Color.FromArgb(51,65,85);
   if(inbox==null)return;
   inboxStatus.Text=syncState;
   int old=messages.SelectedIndex;
   string selected=old>=0&&old<displayed.Count?MailKey(displayed[old]):"";
   var next=new List<Dictionary<string,object>>(unread);
   next.AddRange(archive);
   if(next.Count==displayed.Count&&next.Count>0){
     bool same=true;
     for(int i=0;i<next.Count;i++)if(MailKey(next[i])!=MailKey(displayed[i])||next[i].ContainsKey("confirmed")!=displayed[i].ContainsKey("confirmed"))same=false;
     if(same){ShowSelectedMail(false);return;}
   }
   messages.BeginUpdate();messages.Items.Clear();displayed=next;
   int pick=0;
   for(int i=0;i<displayed.Count;i++){
     var row=displayed[i];
     bool read=row.ContainsKey("confirmed");
     messages.Items.Add((read?"Прочитано · "+row["confirmed"]:"● Нове")+"   |   "+PriorityName(row)+"   |   "+row["title"]);
     if(MailKey(row)==selected&&(!read||unread.Count==0))pick=i;
   }
   if(displayed.Count>0)messages.SelectedIndex=pick;
   messages.EndUpdate();ShowSelectedMail(true);
 }
 void ShowSelectedMail(bool reset){
   int index=messages.SelectedIndex;
   acknowledge.Enabled=index>=0&&index<unread.Count&&!confirming&&!announcementBusy;
   if(!reset)return;
   if(index<0||index>=displayed.Count){messageText.Text="Повідомлень поки немає";return;}
   var row=displayed[index];
   messageText.Text=row["title"]+"\r\n\r\n"+Convert.ToString(row["body"]).Replace("\r\n","\n").Replace("\n","\r\n");
   messageText.SelectionStart=0;
 }
 async Task ConfirmMail(){
   int index=messages.SelectedIndex;
   if(confirming||announcementBusy||index<0||index>=unread.Count)return;
   confirming=true;acknowledge.Enabled=false;
   var row=unread[index];
   try{
     var ok=await Task.Run(()=>Rpc("read_announcement",new {p_device_id=deviceId,p_token=deviceSecret,p_id=row["id"],p_revision=row["revision"]}));
     if(object.Equals(ok,true)){
       unread.Remove(row);
       row["confirmed"]=DateTime.Now.ToString("dd.MM.yyyy HH:mm");
       archive.RemoveAll(x=>object.Equals(x["id"],row["id"]));
       archive.Insert(0,row);if(archive.Count>100)archive.RemoveAt(100);
       syncState="Прочитання підтверджено";
       try{SaveInbox();}catch{syncState="Підтверджено. Архів на диску не збережено.";}
     }else syncState="Повідомлення змінилося. Натисніть «Оновити».";
   }catch{syncState="Не вдалося підтвердити. Спробуйте ще раз.";}
   finally{confirming=false;if(!quitting)RefreshInbox();}
 }
}