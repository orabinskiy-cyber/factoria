using System; using System.Net; using System.IO; using System.Text.RegularExpressions; using System.Collections.Generic;
// Discovery only: unverified search results never control the siren.
static class SmartSources {
 public static string Search(string city,string region){
  string area=String.IsNullOrWhiteSpace(city)?region:city+" "+region;
  string url="https://www.google.com/search?q="+Uri.EscapeDataString("site:t.me "+area+" тривога ОВА офіційний канал");
  var req=(HttpWebRequest)WebRequest.Create(url);req.Timeout=10000;req.ReadWriteTimeout=10000;req.UserAgent="Mozilla/5.0";
  string html;using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream()))html=reader.ReadToEnd();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var lines=new List<string>();
  foreach(Match m in Regex.Matches(WebUtility.HtmlDecode(html),@"https?://t\.me/(?:s/)?([A-Za-z][A-Za-z0-9_]{4,31})(?![A-Za-z0-9_])")){
   string name=m.Groups[1].Value;if(name=="share"||name=="joinchat"||!seen.Add(name))continue;
   lines.Add("https://t.me/"+name);if(lines.Count>=20)break;
  }
  return lines.Count==0?"Кандидатів не знайдено. Пошук може бути заблоковано.":String.Join(Environment.NewLine,lines.ToArray());
 }
}
