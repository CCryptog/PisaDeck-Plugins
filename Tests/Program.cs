using System.IO;
using PisaDeck.Plugin;
using System.Text.Json;

var tracker = new CeaselessCost.Tracker();
void Check(MatchStats stats, string label)
{
    var status=tracker.OnMatch([],stats).Single();
    if(status.Area!=Area.Status || status.Id!="GDB_142" || status.Label!=label)
        throw new Exception($"CeaselessCost expected {label}, got {status}");
}
Check(new(0,0,0,[]),"预计 100 费");
Check(new(31,38,8,[]),"预计 23 费");
Check(new(31,39,8,Enumerable.Repeat(new HandCard("other",1),6).ToList()),"预计 22 费");
Check(new(31,40,8,Enumerable.Repeat(new HandCard("other",2),4).ToList()),"预计 21 费");
Check(new(31,40,8,[]),"预计 21 费");
Check(new(32,40,8,[new("GDB_142",null)]),"预计 20 费");
Check(new(32,40,8,[new("GDB_142",17)]),"17 费");
Check(new(32,40,8,[new("GDB_142",17),new("GDB_142",12)]),"12 / 17 费");
Check(new(50,50,5,[]),"预计 0 费");
Check(new(0,0,0,[]),"预计 100 费");
using var manifest=JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"CeaselessCost.json")));
var ceaseless=manifest.RootElement;
if(ceaseless.GetProperty("entryType").GetString()!=tracker.GetType().FullName ||
    ceaseless.GetProperty("assembly").GetString()!=Path.GetFileName(tracker.GetType().Assembly.Location) ||
    ceaseless.GetProperty("contractVersion").GetInt32()!=2)
    throw new Exception("CeaselessCost manifest mismatch");
Console.WriteLine("CeaselessCost passed");

ZephrysChecks.Run();
if (args is [var logs]) ZephrysChecks.Replay(logs);
