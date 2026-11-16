using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
namespace IFCBatch {
public sealed class ElementProgress {
 public long Processed,Total;public string Caption,Stage;
 public int Percent {get{return (int)Math.Floor(100.0*Processed/Total);}}
 public string Label {get{return String.Format(CultureInfo.GetCultureInfo("ru-RU"),"{0:N0} / {1:N0} эл.",Processed,Total);}}
}
public static class RevitProgress {
 static readonly Regex Counter=new Regex(@"(?<!\d)(?<done>\d(?:[\d\s\u00a0\u202f]*\d)?)\s*(?:of|из|sur|von|de|di|/)\s*(?<total>\d(?:[\d\s\u00a0\u202f]*\d)?)(?!\d)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 public static ElementProgress Parse(string caption){
  if(String.IsNullOrWhiteSpace(caption)||caption.IndexOf("IFC",StringComparison.OrdinalIgnoreCase)<0)return null;
  var match=Counter.Match(caption);long done,total;
  if(!match.Success||!Int64.TryParse(Regex.Replace(match.Groups["done"].Value,@"\s", ""),out done)||!Int64.TryParse(Regex.Replace(match.Groups["total"].Value,@"\s", ""),out total)||total<=0||done<0||done>total)return null;
  return new ElementProgress{Processed=done,Total=total,Caption=caption,Stage=caption.Substring(0,match.Index)};
 }
}
}
