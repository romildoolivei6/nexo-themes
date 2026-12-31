using System.Collections.Concurrent;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NexoThemes.IconManager;

namespace NexoThemes.UI.Controls;

public sealed record LoadedImage(ImageSource[] Frames, int PixelWidth, int PixelHeight, int FrameMs);

/// <summary>Carrega miniaturas fora da thread de interface, com limite de trabalho simultâneo e cache em memória.</summary>
public static class ImageLoader
{
    /// <summary>Teto do cache, em bytes de pixels decodificados.</summary>
    const long MaxBytes = 56L * 1024 * 1024;
    static readonly SemaphoreSlim Slots = new(Math.Clamp(Environment.ProcessorCount - 1, 2, 6));
    static readonly ConcurrentDictionary<string, (Task<LoadedImage?> Task, long Used, long Cost)> Cache = new();
    static long _clock;
    public static IconFactory? Icons { get; set; }

    public static Task<LoadedImage?> LoadAsync(object source, int size)
    {
        if (source is byte[] data) return Task.Run(() => Try(() => FromBytes(data, size)));
        if (source is not string path) return Task.FromResult<LoadedImage?>(null);
        long stamp;
        try { stamp = File.GetLastWriteTimeUtc(path).Ticks; } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return Task.FromResult<LoadedImage?>(null); }
        var key = $"{path}|{stamp}|{size}";
        var entry = Cache.AddOrUpdate(key, _ => (Read(path, size), Interlocked.Increment(ref _clock), Cost(path, size)), (_, e) => (e.Task, Interlocked.Increment(ref _clock), e.Cost));
        var total = Cache.Sum(c => c.Value.Cost);
        if (total > MaxBytes)
            foreach (var old in Cache.OrderBy(c => c.Value.Used))
            {
                if (total < MaxBytes * 3 / 4) break;
                if (Cache.TryRemove(old.Key, out var gone)) total -= gone.Cost;
            }
        return entry.Task;
    }

    /// <summary>Estimativa pelo tamanho pedido; imagens de fundo são 16:9 e cursores animados têm vários quadros.</summary>
    static long Cost(string path, int size) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".ico" or ".cur" => 4L * size * size, ".ani" => 64L * size * size, _ => 4L * size * size * 9 / 16,
    };

    static async Task<LoadedImage?> Read(string path, int size)
    {
        await Slots.WaitAsync().ConfigureAwait(false);
        try { return await Task.Run(() => Try(() => FromFile(path, size))).ConfigureAwait(false); }
        finally { Slots.Release(); }
    }

    static LoadedImage? Try(Func<LoadedImage?> load)
    {
        // Uma miniatura ilegível deixa o espaço vazio; nunca derruba a tela.
        try { return load(); }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    static LoadedImage? FromFile(string path, int size)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var data = File.ReadAllBytes(path);
        if (ext == ".ani")
        {
            var (frames, jiffies) = AniCodec.Decode(data);
            return new([.. frames.Select(f => (ImageSource)Decode(Icons!.PreviewPng(f, size), 0, out _, out _))], size, size, jiffies * 1000 / 60);
        }
        if (ext is ".ico" or ".cur") data = Icons!.PreviewPng(data, size);
        return FromBytes(data, size);
    }

    static LoadedImage FromBytes(byte[] data, int size)
    {
        var image = Decode(data, size, out var w, out var h);
        return new([image], w, h, 0);
    }

    static BitmapSource Decode(byte[] data, int size, out int width, out int height)
    {
        using (var probe = new MemoryStream(data))
        {
            var frame = BitmapFrame.Create(probe, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
            (width, height) = (frame.PixelWidth, frame.PixelHeight);
        }
        var b = new BitmapImage();
        b.BeginInit();
        b.CacheOption = BitmapCacheOption.OnLoad;
        b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        if (size > 0 && Math.Max(width, height) > size) { if (width >= height) b.DecodePixelWidth = size; else b.DecodePixelHeight = size; }
        b.StreamSource = new MemoryStream(data);
        b.EndInit();
        b.Freeze();
        return b;
    }
}
