using System.Net;
using System.Security.Cryptography;
using System.Text;
using NexoThemes.Core.Common;
using NexoThemes.Updater;

namespace NexoThemes.Tests;

public class UpdaterTests
{
    /// <summary>GitHub de mentira, com assinatura de verdade.</summary>
    sealed class FakeGitHub : HttpMessageHandler
    {
        public readonly ECDsa Key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        public readonly Dictionary<string, byte[]> Files = [];
        public string Tag = "v2.0.0";
        public string PublicKey => Convert.ToBase64String(Key.ExportSubjectPublicKeyInfo());
        const string Base = "https://github.com/dono/repo/releases/download/x/";

        public FakeGitHub(string signedVersion = "2.0.0", bool sign = true, bool breakInstaller = false)
        {
            var installer = RandomNumberGenerator.GetBytes(200_000);
            var manifest = Encoding.UTF8.GetBytes(Json.Write(new UpdateManifest(signedVersion, "NexoThemesSetup.exe", installer.Length, FileUtil.Sha256(installer))));
            if (breakInstaller) installer[5] ^= 1;
            Files["NexoThemesSetup.exe"] = installer;
            Files["atualizacao.json"] = manifest;
            if (sign) Files["atualizacao.json.sig"] = Encoding.ASCII.GetBytes(Convert.ToBase64String(Key.SignData(manifest, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)));
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
        {
            var url = r.RequestUri!.ToString();
            byte[]? body = url.EndsWith("/releases/latest")
                ? Encoding.UTF8.GetBytes($"{{\"tag_name\":\"{Tag}\",\"body\":\"Novidades\",\"html_url\":\"https://github.com/dono/repo\",\"assets\":[{string.Join(",", Files.Keys.Select(k => $"{{\"name\":\"{k}\",\"browser_download_url\":\"{Base}{k}\"}}"))}]}}")
                : url.StartsWith(Base) ? Files.GetValueOrDefault(url[Base.Length..]) : null;
            return Task.FromResult(body is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
        }
    }

    static UpdateService Service(FakeGitHub g, string installed = "1.0.0", string? key = null) => new(g, "dono", "repo", key ?? g.PublicKey, Version.Parse(installed));

    [Fact]
    public async Task Encontra_baixa_e_confere()
    {
        using var t = new TempFolder();
        var g = new FakeGitHub();
        var s = Service(g);
        var u = await s.CheckAsync();
        Assert.Equal(("2.0.0", "Novidades"), (u!.Version.ToString(3), u.Notes));
        var file = await s.DownloadAsync(u, t.Path);
        Assert.Equal(g.Files["NexoThemesSetup.exe"], File.ReadAllBytes(file));
    }

    [Theory]
    [InlineData("2.0.0")]
    [InlineData("2.1.0")]
    public async Task Nao_oferece_versao_igual_ou_anterior(string installed) => Assert.Null(await Service(new(), installed).CheckAsync());

    [Fact]
    public async Task Recusa_sem_assinatura_ou_com_outra_chave()
    {
        await Assert.ThrowsAsync<NexoException>(() => Service(new(sign: false)).CheckAsync());
        await Assert.ThrowsAsync<NexoException>(() => Service(new(), key: new FakeGitHub().PublicKey).CheckAsync());
    }

    [Fact]
    public async Task Recusa_versao_antiga_republicada_com_nome_novo() => await Assert.ThrowsAsync<NexoException>(() => Service(new(signedVersion: "1.5.0")).CheckAsync());

    [Fact]
    public async Task Descarta_instalador_adulterado()
    {
        using var t = new TempFolder();
        var s = Service(new(breakInstaller: true));
        var u = await s.CheckAsync();
        await Assert.ThrowsAsync<NexoException>(() => s.DownloadAsync(u!, t.Path));
        Assert.Empty(Directory.EnumerateFiles(t.Path));
    }

    [Fact]
    public void Chave_publica_embutida_e_valida()
    {
        using var k = ECDsa.Create();
        k.ImportSubjectPublicKeyInfo(Convert.FromBase64String(UpdateService.PublicKey), out _);
        Assert.Equal(256, k.KeySize);
        Assert.False(UpdateService.Verify([1], "lixo"u8.ToArray(), UpdateService.PublicKey));
    }
}
