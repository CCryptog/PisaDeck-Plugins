using PisaDeck.Plugin;
using System.Text.Json;

var plugin = new CardHighlight.Highlight();
var result = plugin.OnChanged([
    new Row(Area.Deck, "one", "一", 1, 1),
    new Row(Area.Deck, "two", "二", 2, 2),
    new Row(Area.Friendly, "three", "三", 3, 1),
    new Row(Area.Opponent, "four", "四", 4, 1),
    new Row(Area.Deck, "", "未知", null, 1)
]).ToArray();
if (result is not [{Area: Area.Deck, Id: "one", Label: "仅剩"}] || plugin.OnChanged([]).Any())
    throw new Exception("CardHighlight returned unexpected marks");
using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
var info = document.RootElement;
if (info.GetProperty("entryType").GetString() != plugin.GetType().FullName ||
    info.GetProperty("assembly").GetString() != Path.GetFileName(plugin.GetType().Assembly.Location) ||
    info.GetProperty("contractVersion").GetInt32() != 1)
    throw new Exception("Plugin manifest does not match the compiled assembly");
Console.WriteLine("CardHighlight passed");
