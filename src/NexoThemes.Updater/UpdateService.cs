using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;

namespace NexoThemes.Updater;

/// <summary>Conteúdo de atualizacao.json, publicado e assinado junto com cada versão.</summary>
public sealed record UpdateManifest(string Version, string File, long Size, string Sha256);

public sealed record UpdateInfo(Version Version, string Notes, string PageUrl, string InstallerUrl, UpdateManifest Manifest);

/// <summary>
/// Consulta o GitHub Releases só quando o usuário pede. Nenhum token é usado ou guardado: o repositório das versões precisa ser público.
/// Autenticidade: a assinatura ECDSA de atualizacao.json é conferida com a chave pública abaixo, e o instalador
/// precisa ter exatamente o SHA-256 que o arquivo assinado declara.
/// </summary>
public sealed class UpdateService
{
    public const string ManifestAsset = "atualizacao.json";
    public const string SignatureAsset = "atualizacao.json.sig";
    public const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE4e6XqxbhN2+gEldZxRVTfllDdbDno/mjDoobRYhY7K9PXryMv6nvi37OrwRF5691bY7rDbkeJp0hpMAqUsCTDQ==";
    const long MaxInstaller = 600L * 1024 * 1024;

    readonly HttpClient _http;
    readonly string _owner, _repository, _publicKey;
    readonly Version _installed;

    public UpdateService(HttpMessageHandler? handler = null, string owner = AppInfo.RepositoryOwner, string repository = AppInfo.RepositoryName, string publicKey = PublicKey, Version? installed = null)
    {
        (_owner, _repository, _publicKey, _installed) = (owner, repository, publicKey, installed ?? AppInfo.Version);
        _http = new HttpClient(handler ?? new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(15) }) { Timeout = TimeSpan.FromMinutes(20) };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("NexoThemes", AppInfo.VersionText));
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
    }

    /// <returns>A atualização disponível ou nulo se a versão instalada já for a mais nova.</returns>
    public async Task<UpdateInfo?> CheckAsync(CancellationToken cancel = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            using var response = await _http.GetAsync($"https://api.github.com/repos/{_owner}/{_repository}/releases/latest", limit.Token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound) throw new NexoException(Loc.T("Ainda não há versões publicadas para consulta."));
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) throw new NexoException(Loc.T("O GitHub limitou as consultas por enquanto. Tente de novo em alguns minutos."));
            response.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(limit.Token).ConfigureAwait(false));
            var root = doc.RootElement;
            if (!TryVersion(root.GetProperty("tag_name").GetString(), out var version)) throw Corrupt();
            if (version <= _installed) return null;

            var assets = root.GetProperty("assets").EnumerateArray().ToDictionary(a => a.GetProperty("name").GetString()!, a => a.GetProperty("browser_download_url").GetString()!);
            if (!assets.TryGetValue(ManifestAsset, out var manifestUrl) || !assets.TryGetValue(SignatureAsset, out var signatureUrl))
                throw new NexoException(Loc.T("A versão {0} foi publicada sem assinatura e não será instalada.", version.ToString(3)));
            var data = await SmallAsync(manifestUrl, limit.Token).ConfigureAwait(false);
            var signature = await SmallAsync(signatureUrl, limit.Token).ConfigureAwait(false);
            if (!Verify(data, signature, _publicKey)) throw new NexoException(Loc.T("A assinatura da atualização é inválida. Nada foi baixado."));
            var manifest = JsonSerializer.Deserialize<UpdateManifest>(data, Json.Options) ?? throw Corrupt();
            // A versão vale pelo que foi assinado, não pelo nome da publicação.
            if (!TryVersion(manifest.Version, out var signed) || signed != version || manifest.Size is <= 0 or > MaxInstaller || Path.GetFileName(manifest.File) != manifest.File || !manifest.File.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) throw Corrupt();
            if (!assets.TryGetValue(manifest.File, out var installer)) throw Corrupt();
            return new(version, root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "", root.GetProperty("html_url").GetString() ?? "", installer, manifest);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancel.IsCancellationRequested)
        {
            throw new NexoException(Loc.T("Não foi possível falar com o GitHub. Verifique sua conexão."), e);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { throw new NexoException(Corrupt().Message, e); }
    }

    static NexoException Corrupt() => new(Loc.T("As informações da atualização estão corrompidas."));

    public static bool TryVersion(string? tag, out Version version)
    {
        version = new();
        if (!Version.TryParse(tag?.TrimStart('v', 'V'), out var v)) return false;
        version = new(v.Major, v.Minor, Math.Max(0, v.Build));
        return true;
    }

    async Task<byte[]> SmallAsync(string url, CancellationToken cancel)
    {
        CheckUrl(url);
        using var r = await _http.GetAsync(url, cancel).ConfigureAwait(false);
        r.EnsureSuccessStatusCode();
        if (r.Content.Headers.ContentLength > 64 * 1024) throw Corrupt();
        return await r.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
    }

    void CheckUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != "https" || u.Host != "github.com"
            || !u.AbsolutePath.StartsWith($"/{_owner}/{_repository}/releases/download/", StringComparison.OrdinalIgnoreCase)) throw Corrupt();
    }

    public static bool Verify(byte[] data, byte[] signatureBase64, string publicKey)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            var signature = Convert.FromBase64String(System.Text.Encoding.ASCII.GetString(signatureBase64).Trim());
            return key.VerifyData(data, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (Exception e) when (e is CryptographicException or FormatException) { return false; }
    }

    /// <summary>Baixa o instalador, confere tamanho e SHA-256 e só então devolve o caminho.</summary>
    public async Task<string> DownloadAsync(UpdateInfo update, string folder, IProgress<double>? progress = null, CancellationToken cancel = default)
    {
        CheckUrl(update.InstallerUrl);
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, update.Manifest.File);
        var partial = target + ".parcial";
        try
        {
            using (var r = await _http.GetAsync(update.InstallerUrl, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
            {
                r.EnsureSuccessStatusCode();
                await using var source = await r.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                await using var file = new FileStream(partial, FileMode.Create);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[128 * 1024];
                long total = 0;
                for (int n; (n = await source.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0;)
                {
                    if ((total += n) > update.Manifest.Size) throw Mismatch();
                    hash.AppendData(buffer, 0, n);
                    await file.WriteAsync(buffer.AsMemory(0, n), cancel).ConfigureAwait(false);
                    progress?.Report((double)total / update.Manifest.Size);
                }
                if (total != update.Manifest.Size || !Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(update.Manifest.Sha256, StringComparison.OrdinalIgnoreCase)) throw Mismatch();
            }
            File.Move(partial, target, overwrite: true);
            return target;
        }
        catch (Exception e) when (e is HttpRequestException or IOException) { throw new NexoException(Loc.T("O download foi interrompido. Tente de novo."), e); }
        finally { File.Delete(partial); }
    }

    static NexoException Mismatch() => new(Loc.T("O arquivo baixado não corresponde ao publicado e foi descartado."));
}
