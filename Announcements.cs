using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
partial class MainForm {
 Timer announcementTimer=new Timer(); bool announcementBusy; Form announcementPopup; string shownKey="";
 void InitAnnouncements(){announcementTimer.Interval=15000;announcementTimer.Tick+=async(s,e)=>await PollAnnouncements();announcementTimer.Start();}
 async Task PollAnnouncements(){if(announcementBusy||deviceId==""||quitting)return;announcementBusy=true;try{var rows=(object[])await Task.Run(()=>Rpc("fetch_announcements",new {p_device_id=deviceId,p_token=deviceSecret}));if(quitting){CloseAnnouncement();return;}if(rows.Length==0){CloseAnnouncement();return;}var a=(Dictionary<string,object>)rows[0];string id=(string)a["id"];int rev=Convert.ToInt32(a["revision"]);string key=id+":"+rev;if(announcementPopup!=null&&!announcementPopup.IsDisposed&&shownKey==key)return;CloseAnnouncement();shownKey=key;var f=new Form{Text="Factoria — Повідомлення",Width=580,Height=420,TopMost=false,StartPosition=FormStartPosition.CenterScreen,BackColor=BackColor,ForeColor=ForeColor,Font=Font};announcementPopup=f;var p=Stack(BackColor,16);f.Controls.Add(p);p.Controls.Add(Heading((string)a["title"],20,(string)a["priority"]=="urgent"?Color.OrangeRed:Color.Gold));var body=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Width=490,Height=220,Text=(string)a["body"],BackColor=BackColor,ForeColor=ForeColor};p.Controls.Add(body);var b=new Button{Text="ОЗНАЙОМИВСЯ",AutoSize=true};p.Controls.Add(b);b.Click+=async(s,e)=>{b.Enabled=false;try{var ok=await Task.Run(()=>Rpc("read_announcement",new {p_device_id=deviceId,p_token=deviceSecret,p_id=id,p_revision=rev}));if(object.Equals(ok,true)){f.Close();}else{if(!f.IsDisposed)f.Close();}}catch{if(!f.IsDisposed){b.Enabled=true;b.Text="Повторити підтвердження";}}};f.FormClosed+=(s,e)=>{if(announcementPopup==f)announcementPopup=null;};f.Show();}catch{}finally{announcementBusy=false;}}
 void CloseAnnouncement(){if(announcementPopup!=null&&!announcementPopup.IsDisposed)announcementPopup.Close();}
}
