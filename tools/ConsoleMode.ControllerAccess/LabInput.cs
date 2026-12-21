#if CONTROLLER_ACCESS_LAB
using System.Text.Json;
using ConsoleMode.Services;

namespace ConsoleMode.ControllerAccess;

internal static partial class Program
{
    private static long _labPackets, _labMotionFrames, _labDpadFrames;
    private static void AddLabInput(List<AccessPad> pads)
    {
        if (pads.Count != 0) return;
        var path = Path.Combine(AppContext.BaseDirectory, "state", "lab-input.json");
        try
        {
            if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > TimeSpan.FromMilliseconds(600)) return;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length is < 2 or > 1024) return;
            using var json = JsonDocument.Parse(stream);
            var data = json.RootElement;
            if (!data.GetProperty("Connected").GetBoolean()) return;
            double Axis(string key)
            {
                var axis = data.GetProperty(key).GetDouble();
                return double.IsFinite(axis) ? Math.Clamp(axis, -1, 1) : 0;
            }
            bool Flag(string key) => data.TryGetProperty(key, out var property) && property.GetBoolean();
            var x = Axis("X"); var y = Axis("Y");
            var up = Flag("Up"); var down = Flag("Down"); var left = Flag("Left"); var right = Flag("Right");
            _labPackets++;
            if (Math.Abs(x) > .18 || Math.Abs(y) > .18) _labMotionFrames++;
            if (up || down || left || right) _labDpadFrames++;
            pads.Add(new(new("isolated-lab-controller", x, y, 0, 0, data.GetProperty("A").GetBoolean()),
                data.GetProperty("Menu").GetBoolean(), data.GetProperty("B").GetBoolean(),
                up, down, left, right));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException) { }
    }
}
#endif
