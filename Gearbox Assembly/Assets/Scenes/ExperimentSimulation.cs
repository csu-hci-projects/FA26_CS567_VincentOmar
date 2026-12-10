using System;
using System.IO;
using System.Collections.Generic;

// Explicit demo data only. Never called when an observed participant starts.
public static class ExperimentSimulation
{
    public static string Generate(string root, int seed = 567)
    {
        var random = new Random(seed);
        var rows = new List<string> { ExperimentResults.SummaryHeader };
        for (int participant = 1; participant <= 6; participant++)
        {
            var result = new ExperimentResults(root, "SIM" + participant.ToString("000"), "Simulated");
            double preview = random.Next(20, 81);
            for (int experiment = 1; experiment <= 2; experiment++)
            {
                result.BeginTrial();
                double elapsed = 0;
                result.Event(experiment, "Gears", 0, "Experiment" + experiment + "Start", "", "", "SIMULATED: generated with seed " + seed, false);
                int gears = experiment == 1 ? 5 : 7;
                for (int index = 0; index < gears + 3; index++)
                {
                    string stage = index < gears ? "Gears" : index < gears + 2 ? "Shafts" : "Handle";
                    string id = index < gears ? "Gear_Socket_" + (index + 1) : index == gears ? "Input_Shaft" : index == gears + 1 ? "Output_Shaft" : "Handle";
                    int retries = random.Next(0, 3);
                    for (int retry = 0; retry < retries; retry++)
                    {
                        elapsed += random.Next(3, 16);
                        result.Event(experiment, stage, elapsed, "PartPlaced", id, id, "SIMULATED attempt", true);
                        string error = new[] { "SequenceError", "PlacementError", "OrientationError" }[random.Next(3)];
                        result.Event(experiment, stage, elapsed, error, id, id, "SIMULATED error", true);
                        elapsed += random.Next(1, 6);
                        result.Event(experiment, stage, elapsed, "PartRemoved", id, id, "SIMULATED removal", true);
                    }
                    if (random.Next(5) == 0)
                    {
                        elapsed += random.Next(2, 8);
                        result.Event(experiment, stage, elapsed, "PartRespawned", id, "", "SIMULATED recovery", true);
                    }
                    elapsed += random.Next(5, 23);
                    result.Event(experiment, stage, elapsed, "PartPlaced", id, id, "SIMULATED placement", true);
                    result.Event(experiment, stage, elapsed, "CorrectPlacement", id, id, "SIMULATED correct placement", true);
                }
                result.Event(experiment, "Complete", elapsed, "Experiment" + experiment + "Complete", "", "", "SIMULATED completion", false);
                result.Finish(experiment, "Completed", elapsed, preview);
                if (!result.Flush()) throw new IOException(result.LastError);
            }
            var summary = File.ReadAllLines(Path.Combine(result.DirectoryPath, "summary.csv"));
            for (int i = 1; i < summary.Length; i++) rows.Add(summary[i]);
        }
        string combined = Path.Combine(root, "Simulated", "simulated_participants_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".csv");
        File.WriteAllLines(combined, rows);
        return combined;
    }
}
