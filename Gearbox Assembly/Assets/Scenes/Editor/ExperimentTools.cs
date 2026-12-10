using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class ExperimentTools
{
    [MenuItem("Gearbox/Results/Open observed results")]
    static void OpenResults()
    {
        string path = Path.Combine(ExperimentManager.ProjectResultsRoot, "Observed");
        Directory.CreateDirectory(path);
        EditorUtility.RevealInFinder(path);
    }
    [MenuItem("Gearbox/Results/Generate six SIMULATED participants")]
    static void Generate()
    {
        string path = ExperimentSimulation.Generate(Path.Combine(Application.dataPath, "..", "Results"));
        EditorUtility.RevealInFinder(path);
    }
    [MenuItem("Gearbox/Results/Export observed summaries")]
    static void Export()
    {
        string root = Path.Combine(ExperimentManager.ProjectResultsRoot, "Observed");
        if (!Directory.Exists(root)) { EditorUtility.DisplayDialog("Results", "No observed sessions yet.", "OK"); return; }
        string target = EditorUtility.SaveFilePanel("Export observed results", "", "observed_results.csv", "csv");
        if (string.IsNullOrEmpty(target)) return;
        var rows = Directory.GetFiles(root, "summary.csv", SearchOption.AllDirectories).OrderBy(p => p).SelectMany(p => File.ReadAllLines(p).Skip(1));
        File.WriteAllLines(target, new[] { ExperimentResults.SummaryHeader }.Concat(rows));
        EditorUtility.RevealInFinder(target);
    }
}
