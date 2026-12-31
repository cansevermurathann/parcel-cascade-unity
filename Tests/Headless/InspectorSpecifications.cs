using System;
using System.IO;
using System.Text.Json;
using ParcelCascade.Core;
using ParcelCascade.Diagnostics;

public static class InspectorSpecifications
{
    public static void Run()
    {
        string folder = Path.Combine(Path.GetTempPath(), "parcel-inspect-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "save.json");
        try
        {
            var rules = new LevelRules(3, 3, 10, 42, 100, 100);
            var game = new GameSession(rules); game.Tap(game.Hint()[0]);
            var codec = new SaveInspector.JsonCheckpointCodec();
            string text = codec.Encode(ReplayCheckpoint.Capture(0, game));
            File.WriteAllText(path, text);
            var output = new StringWriter(); var error = new StringWriter();
            Check(SaveInspector.Run(new[] { "--inspect-save", path }, output, error) == 0, "valid JSON failed");
            using (var json = JsonDocument.Parse(output.ToString()))
            {
                Check(json.RootElement.GetProperty("score").GetInt32() == game.Score, "score differs");
                Check(json.RootElement.GetProperty("acceptedMoves").GetInt32() == 1, "journal differs");
                int i = 0;
                foreach (var cell in json.RootElement.GetProperty("board").EnumerateArray())
                    Check(cell.GetInt32() == game.Cell(i++), "board differs");
            }
            Check(File.ReadAllText(path) == text && Directory.GetFiles(folder).Length == 1, "inspection wrote files");
            string[] bad = { "{", "null", "{}", text.Replace("\"version\":1", "\"version\":2"),
                text.Replace("\"taps\":[", "\"taps\":[-1,"), text.Replace("\"width\":3", "\"width\":999"),
                new string(' ', CheckpointStore.MaximumBytes + 1) };
            foreach (string invalid in bad)
            {
                File.WriteAllText(path, invalid); output = new StringWriter();
                Check(SaveInspector.Run(new[] { "--inspect-save", path }, output, error) == 1 && output.ToString().Length == 0,
                    "malformed checkpoint accepted");
            }
            File.WriteAllText(path, text.Replace("\"taps\":[", "\"taps\":[-1,"));
            error = new StringWriter(); output = new StringWriter();
            Check(SaveInspector.Run(new[] { "--inspect-save", path }, output, error) == 1 &&
                error.ToString().Contains("command 0 (zero-based), cell -1: OutOfBounds") && output.ToString().Length == 0,
                "CLI did not report failing replay command");
            File.WriteAllBytes(path, new byte[] { 0xc3, 0x28 });
            Check(SaveInspector.Run(new[] { "--inspect-save", path }, output, error) == 1, "bad UTF-8 accepted");
            File.Delete(path);
            Check(SaveInspector.Run(new[] { "--inspect-save", path }, output, error) == 1, "missing file accepted");
            Check(SaveInspector.Run(new[] { "--unknown" }, output, error) == 2, "usage exit code differs");
        }
        finally { Directory.Delete(folder, true); }
    }
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
}
