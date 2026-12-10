using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

public sealed class ExperimentResults
{
    public const string SummaryHeader = "Participant,Session,DataSource,Experiment,Status,DurationSeconds,PreviewSeconds,Placements,CorrectPlacements,SequenceErrors,PlacementErrors,OrientationErrors,Removals,Respawns";
    public const string EventHeader = "Participant,Session,DataSource,Utc,Experiment,Stage,ElapsedSeconds,Event,Part,Socket,Details";
    public string DirectoryPath { get; private set; }
    public string LastError { get; private set; }
    public int PendingCount => pending.Count;
    public readonly string Participant, Session, DataSource;
    readonly Queue<KeyValuePair<string, string>> pending = new Queue<KeyValuePair<string, string>>();
    readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    public ExperimentResults(string root, string participant, string source = "Observed")
    {
        Participant = participant;
        DataSource = source;
        Session = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff", CultureInfo.InvariantCulture) + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        DirectoryPath = Path.Combine(root, source, Session);
    }
    public static string Csv(params object[] values) => string.Join(",", values.Select(v => "\"" + Convert.ToString(v, CultureInfo.InvariantCulture).Replace("\"", "\"\"") + "\""));
    public void BeginTrial() { counts.Clear(); }
    public void Event(int experiment, string stage, double elapsed, string type, string part, string socket, string details, bool count)
    {
        if (count) counts[type] = Count(type) + 1;
        Queue("events.csv", Csv(Participant, Session, DataSource, DateTime.UtcNow.ToString("O"), experiment, stage,
            Math.Round(elapsed, 3), type, part, socket, details));
    }
    public int Count(string type) => counts.TryGetValue(type, out int n) ? n : 0;
    public void Finish(int experiment, string status, double duration, double preview)
    {
        Queue("summary.csv", Csv(Participant, Session, DataSource, experiment, status, Math.Round(duration, 3), Math.Round(preview, 3),
            Count("PartPlaced"), Count("CorrectPlacement"), Count("SequenceError"), Count("PlacementError"),
            Count("OrientationError"), Count("PartRemoved"), Count("PartRespawned")));
    }
    void Queue(string name, string row) { pending.Enqueue(new KeyValuePair<string, string>(name, row)); Flush(); }
    public bool Flush()
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            while (pending.Count > 0)
            {
                var next = pending.Peek();
                string path = Path.Combine(DirectoryPath, next.Key);
                if (!File.Exists(path)) File.WriteAllText(path, (next.Key == "events.csv" ? EventHeader : SummaryHeader) + "\n");
                File.AppendAllText(path, next.Value + "\n");
                pending.Dequeue();
            }
            LastError = null;
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { LastError = e.Message; return false; }
    }
}
