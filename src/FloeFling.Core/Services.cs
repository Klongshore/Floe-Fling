using System.Globalization;
using System.Text;

namespace FloeFling.Core;

public enum SoundId
{
    Click,
    Slide,
    Whoosh,
    Thwack,
    Bounce,
    Skip,
    Splash,
    Flap,
    Eel,
    Boing,
    Thud,
    Fanfare,
    Medal,
}

public interface ISoundOut
{
    void Play(SoundId id);
    bool SoundOn { get; set; }
    bool MusicOn { get; set; }
}

public sealed class SilentSound : ISoundOut
{
    public void Play(SoundId id) { }
    public bool SoundOn { get; set; }
    public bool MusicOn { get; set; }
}

/// <summary>The player's longest throws and their settings.</summary>
public sealed class Records
{
    public const int TopCount = 5;

    public List<double> Top { get; } = new();
    public int Throws { get; set; }
    public bool SoundOn { get; set; } = true;
    public bool MusicOn { get; set; } = true;

    public double Best => Top.Count > 0 ? Top[0] : 0;

    /// <summary>Adds a distance. Returns its place in the top list (1 = new best), or 0 if it didn't make the list.</summary>
    public int Add(double distance)
    {
        Throws++;
        distance = Math.Round(distance, 1);
        int place = Top.Count(d => d >= distance) + 1;
        if (place > TopCount) return 0;
        Top.Insert(place - 1, distance);
        if (Top.Count > TopCount) Top.RemoveAt(Top.Count - 1);
        return place;
    }

    public string Serialize()
    {
        var sb = new StringBuilder();
        sb.AppendLine("throws=" + Throws.ToString(CultureInfo.InvariantCulture));
        sb.AppendLine("sound=" + (SoundOn ? 1 : 0));
        sb.AppendLine("music=" + (MusicOn ? 1 : 0));
        for (int i = 0; i < Top.Count; i++)
            sb.AppendLine($"top{i + 1}=" + Top[i].ToString("0.0", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    public static Records Parse(string? text)
    {
        var r = new Records();
        if (string.IsNullOrWhiteSpace(text)) return r;
        var tops = new List<double>();
        foreach (var line in text.Split('\n'))
        {
            var parts = line.Trim().Split('=', 2);
            if (parts.Length != 2) continue;
            var key = parts[0];
            if (key.StartsWith("top", StringComparison.Ordinal))
            {
                if (double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && d >= 0 && d < 100000)
                    tops.Add(d);
                continue;
            }
            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) continue;
            if (key == "throws") r.Throws = Math.Max(0, v);
            else if (key == "sound") r.SoundOn = v != 0;
            else if (key == "music") r.MusicOn = v != 0;
        }
        r.Top.AddRange(tops.OrderByDescending(d => d).Take(TopCount));
        return r;
    }
}

public interface IRecordStore
{
    Records Load();
    void Save(Records records);
}

public sealed class MemoryRecordStore : IRecordStore
{
    private Records _r = new();
    public Records Load() => _r;
    public void Save(Records records) => _r = records;
}

/// <summary>Keeps records in a small text file.</summary>
public sealed class FileRecordStore : IRecordStore
{
    private readonly string _path;
    public FileRecordStore(string path) => _path = path;

    public Records Load()
    {
        try
        {
            return File.Exists(_path) ? Records.Parse(File.ReadAllText(_path)) : new Records();
        }
        catch (IOException) { return new Records(); }
        catch (UnauthorizedAccessException) { return new Records(); }
    }

    public void Save(Records records)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, records.Serialize());
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
