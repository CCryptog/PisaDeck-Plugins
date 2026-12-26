using System.IO;
using System.Text.Json;
using System.Windows;
using PisaDeck.Plugin;

namespace Zephrys;

public sealed class Tracker : IMatchPlugin
{
    string settings = "";
    PowerLog? log;
    Hover? hover;

    public void Initialize(string settingsDirectory)
    {
        var home = Directory.GetParent(settingsDirectory)?.Parent;
        if (home != null) settings = Path.Combine(home.FullName, "settings.json");
    }

    public void OnStart() => log = new PowerLog(settings);

    public IEnumerable<Mark> OnMatch(IReadOnlyList<Row> rows, MatchStats stats)
    {
        Preview[] previews = [];
        if (log != null && stats.Hand.Any(c => Game.IsZephrys(c.Id)))
        {
            try
            {
                previews = log.Read(stats.Hand, rows.Any(r => r.Area == Area.Deck && r.Count > 1));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                InvalidDataException or JsonException or ArgumentException or InvalidOperationException or FormatException)
            {
                log = new PowerLog(settings);
            }
        }
        Publish(previews);
        return [];
    }

    void Publish(Preview[] previews)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted) return;
        dispatcher.InvokeAsync(() =>
        {
            if (previews.Length == 0)
            {
                hover?.Dispose();
                hover = null;
            }
            else (hover ??= new Hover()).Update(previews);
        });
    }

    public void OnEnd()
    {
        log = null;
        Publish([]);
    }
    public void Shutdown() => OnEnd();
}
