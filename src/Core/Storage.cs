using System.Text.Json;
namespace Hub;

public sealed class Store(string root)
{
    public string Root { get; } = Directory.CreateDirectory(root).FullName;
    public string At(string name) => Path.Combine(Root, name);
    public T Load<T>(string name, T fallback)
    {
        try { return Data.Parse<T>(File.ReadAllText(At(name))); } catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidDataException) { return fallback; }
    }
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { using (var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) { f.Write(System.Text.Encoding.UTF8.GetBytes(text)); f.Flush(true); } File.Move(temp, path, true); }
        finally { File.Delete(temp); }
    }
    public void Save<T>(string name, T item) => Write(At(name), JsonSerializer.Serialize(item, Data.Json));
    public void Log(string action, Exception? error = null)
    {
        try { Directory.CreateDirectory(At("logs")); File.AppendAllText(At("logs/hub.log"), $"{DateTimeOffset.Now:O} {action} {error?.GetType().Name} {error?.HResult}\n"); } catch (IOException) { }
    }
}
