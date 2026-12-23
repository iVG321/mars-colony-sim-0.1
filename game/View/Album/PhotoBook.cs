using System.IO;
using System.Text.Json;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>One print: its picture file, when and what it is of, the words under it, and where the camera stood (CameraRig's own numbers).</summary>
public sealed record Print(string File, string Moment, double Sol, string When, string Title, string Line, IReadOnlyList<string> People, double Keep,
    float X, float Y, float Z, float Distance, float YawDeg, float PitchDeg, float FovDeg)
{
    /// <summary>The log line it goes with (LogKind and its sol), or -1.</summary>
    public int LogKind { get; init; } = -1;
    public double LogSol { get; init; } = -1;
    /// <summary>The newest log line when it was taken: a colony whose log lacks it is another life of this one, and the print is not of it.</summary>
    public int LastKind { get; init; } = -1;
    public double LastSol { get; init; } = -1;
}

/// <summary>
/// One colony's album on the disk: a folder beside the saves, named after the start and its map's seed, with the prints and album.json. A save
/// says nothing about it. Go back to an older save and play on differently, and only the prints of what that colony has lived through show.
/// </summary>
public sealed class PhotoBook
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _dir;
    readonly int _most;
    List<Print> _all = new();

    public PhotoBook(string albums, string colony, int mostPrints, int mostAlbums)
    {
        _dir = Path.Combine(albums, string.Concat(colony.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_')));
        _most = mostPrints;
        try
        {
            string index = Path.Combine(_dir, "album.json");
            if (File.Exists(index)) _all = JsonSerializer.Deserialize<List<Print>>(File.ReadAllText(index)) ?? new();
            _all.RemoveAll(p => !File.Exists(FileOf(p)));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { GD.Print("album: starts empty: " + e.Message); _all = new(); }
        try
        {
            if (!Directory.Exists(albums)) return;
            foreach (var old in new DirectoryInfo(albums).GetDirectories().Where(d => d.FullName != Path.GetFullPath(_dir) && File.Exists(Path.Combine(d.FullName, "album.json")))
                         .OrderByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d.FullName, "album.json"))).Skip(Math.Max(0, mostAlbums - 1)))
            {
                // only what an album is made of: nothing else somebody may have put there
                foreach (var f in old.GetFiles("*.jpg")) f.Delete();
                File.Delete(Path.Combine(old.FullName, "album.json"));
                if (!old.EnumerateFileSystemInfos().Any()) old.Delete();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.Print("album: old albums stay: " + e.Message); }
    }

    public string FileOf(Print p) => Path.Combine(_dir, p.File);
    public string Folder => _dir;

    /// <summary>The prints of this colony as it has lived so far, oldest first.</summary>
    public List<Print> Of(ColonySnapshot s)
    {
        var log = new HashSet<(int, double)>();
        foreach (var e in s.Log) log.Add(((int)e.Kind, e.Sol));
        double from = s.Log.Count > 0 ? s.Log[0].Sol : 0;   // the log keeps only so many lines
        return _all.Where(p => p.Sol <= s.Sol + 1e-6 && (p.LastSol < from || log.Contains((p.LastKind, p.LastSol)))).OrderBy(p => p.Sol).ToList();
    }

    /// <summary>A new print (its file is written already). Past the most an album holds, the one least worth keeping goes, an old one before a new one.</summary>
    public void Add(Print p, ColonySnapshot s)
    {
        _all.RemoveAll(o => o.File == p.File);
        _all.Add(p);
        var mine = new HashSet<Print>(Of(s));
        while (_all.Count > _most)
        {
            // a life not lived goes first
            var drop = _all.OrderBy(o => mine.Contains(o) || ReferenceEquals(o, p)).ThenBy(o => o.Keep).ThenBy(o => o.Sol).First();
            _all.Remove(drop);
            try { File.Delete(FileOf(drop)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        try
        {
            Directory.CreateDirectory(_dir);
            string index = Path.Combine(_dir, "album.json"), fresh = index + ".new";
            File.WriteAllText(fresh, JsonSerializer.Serialize(_all, Json));
            File.Move(fresh, index, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.Print("album: not written: " + e.Message); }
    }
}
