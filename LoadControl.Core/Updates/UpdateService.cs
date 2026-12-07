using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace LoadControl.Core.Updates;

/// <summary>
/// 更新包下载进度快照。
/// </summary>
/// <param name="ReceivedBytes">已接收的字节数。</param>
/// <param name="TotalBytes">服务端声明的总字节数，未提供时为 null。</param>
public readonly record struct UpdateDownloadProgress(long ReceivedBytes, long? TotalBytes);

/// <summary>
/// 一次 GitHub 发布中与在线更新相关的信息。
/// </summary>
public sealed class ReleaseInfo
{
    /// <summary>发布标签，例如 v1.0.1。</summary>
    public required string TagName { get; init; }

    /// <summary>补齐为四段后的版本号，可直接与程序集版本比较。</summary>
    public required Version Version { get; init; }

    /// <summary>发布说明正文，未填写时为空字符串。</summary>
    public required string Notes { get; init; }

    /// <summary>可下载的 exe 资产地址；该发布未附带 exe 时为 null。</summary>
    public Uri? DownloadUri { get; init; }

    /// <summary>exe 资产文件名。</summary>
    public string? AssetName { get; init; }

    /// <summary>exe 资产大小（字节），未知时为 0。</summary>
    public long AssetSizeBytes { get; init; }

    /// <summary>GitHub 提供的 SHA-256 摘要（十六进制），未提供时为 null。</summary>
    public string? Sha256 { get; init; }
}

/// <summary>
/// 基于 GitHub Releases 的版本查询与更新包下载。
/// </summary>
/// <remarks>
/// 只读取 latest 发布：GitHub 会自动排除草稿与预发布，
/// 避免把测试版本当作正式更新推送给现场设备。
/// </remarks>
public static class UpdateService
{
    /// <summary>GitHub 仓库标识，发布与检查必须指向同一仓库。</summary>
    public const string Repository = "AdonisZeng/LoadControl";

    private const string LatestReleaseUrl =
        "https://api.github.com/repos/" + Repository + "/releases/latest";

    private const string PreferredAssetName = "LoadControl.exe";

    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(30);

    private static readonly HttpClient Http = CreateHttpClient();

    /// <summary>
    /// 查询仓库最新的正式发布版本。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>最新发布信息；仓库尚未发布任何版本时返回 null。</returns>
    /// <exception cref="HttpRequestException">网络不可用或 GitHub API 返回错误。</exception>
    /// <exception cref="OperationCanceledException">取消或超时。</exception>
    public static async Task<ReleaseInfo?> GetLatestReleaseAsync(CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);

        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseUrl);
        request.Headers.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using HttpResponseMessage response = await Http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
            .ConfigureAwait(false);

        // 还没有发布过版本时 GitHub 返回 404，属于正常状态而不是网络故障
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        await using Stream stream = await response.Content
            .ReadAsStreamAsync(timeout.Token)
            .ConfigureAwait(false);

        using JsonDocument document = await JsonDocument
            .ParseAsync(stream, cancellationToken: timeout.Token)
            .ConfigureAwait(false);

        return ParseRelease(document.RootElement);
    }

    /// <summary>
    /// 下载更新包，可选择按 GitHub 提供的摘要校验完整性。
    /// </summary>
    /// <param name="uri">资产下载地址。</param>
    /// <param name="destinationPath">本地保存路径，已存在时覆盖。</param>
    /// <param name="progress">进度回调，可为 null。</param>
    /// <param name="expectedSha256">期望的 SHA-256（十六进制），空值跳过校验。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <exception cref="InvalidDataException">摘要校验不通过，文件已被删除。</exception>
    public static async Task DownloadAsync(
        Uri uri,
        string destinationPath,
        IProgress<UpdateDownloadProgress>? progress,
        string? expectedSha256,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DownloadTimeout);

        string? directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using HttpResponseMessage response = await Http
            .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        long? total = response.Content.Headers.ContentLength;
        progress?.Report(new UpdateDownloadProgress(0, total));

        await using (Stream source = await response.Content
                         .ReadAsStreamAsync(timeout.Token)
                         .ConfigureAwait(false))
        await using (var target = new FileStream(
                         destinationPath,
                         FileMode.Create,
                         FileAccess.Write,
                         FileShare.None,
                         bufferSize: 81920,
                         useAsync: true))
        {
            byte[] buffer = new byte[81920];
            long received = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), timeout.Token)
                    .ConfigureAwait(false);
                received += read;
                progress?.Report(new UpdateDownloadProgress(received, total));
            }
        }

        if (string.IsNullOrWhiteSpace(expectedSha256))
        {
            return;
        }

        string actual = await ComputeSha256Async(destinationPath, timeout.Token).ConfigureAwait(false);
        if (!string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(destinationPath);
            throw new InvalidDataException("下载的更新包校验失败，已删除，请重试。");
        }
    }

    /// <summary>
    /// 从发布标签或程序集版本字符串中解析版本号。
    /// </summary>
    /// <param name="text">版本文本，允许带 v 前缀及预发布、构建后缀。</param>
    /// <returns>补齐为四段的版本号；无法解析时返回 null。</returns>
    public static Version? ParseVersion(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string trimmed = text.Trim();
        if (trimmed.StartsWith('v') || trimmed.StartsWith('V'))
        {
            trimmed = trimmed[1..];
        }

        int length = 0;
        while (length < trimmed.Length
               && (char.IsAsciiDigit(trimmed[length]) || trimmed[length] == '.'))
        {
            length++;
        }

        trimmed = trimmed[..length].TrimEnd('.');
        if (trimmed.Length == 0 || !Version.TryParse(trimmed, out Version? parsed))
        {
            return null;
        }

        // Version 用 -1 表示缺省段，1.2 与 1.2.0 会被判为不等；
        // 统一补齐到四段，保证标签与程序集版本的比较结果符合直觉
        return new Version(
            parsed.Major,
            parsed.Minor,
            Math.Max(parsed.Build, 0),
            Math.Max(parsed.Revision, 0));
    }

    /// <summary>
    /// 解析发布 JSON，提取版本与首选 exe 资产。
    /// </summary>
    private static ReleaseInfo? ParseRelease(JsonElement root)
    {
        string tag = root.TryGetProperty("tag_name", out JsonElement tagElement)
            ? tagElement.GetString() ?? string.Empty
            : string.Empty;

        Version? version = ParseVersion(tag);
        if (version is null)
        {
            return null;
        }

        string notes = root.TryGetProperty("body", out JsonElement bodyElement)
            ? bodyElement.GetString() ?? string.Empty
            : string.Empty;

        Uri? downloadUri = null;
        string? assetName = null;
        long assetSize = 0;
        string? sha256 = null;

        if (root.TryGetProperty("assets", out JsonElement assets)
            && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement asset in assets.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out JsonElement nameElement)
                    ? nameElement.GetString() ?? string.Empty
                    : string.Empty;
                string url = asset.TryGetProperty("browser_download_url", out JsonElement urlElement)
                    ? urlElement.GetString() ?? string.Empty
                    : string.Empty;

                if (name.Length == 0
                    || url.Length == 0
                    || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // 同一发布可能附带多个 exe，优先固定文件名，避免误拿到辅助工具
                bool preferred = string.Equals(
                    name, PreferredAssetName, StringComparison.OrdinalIgnoreCase);
                if (downloadUri is null || preferred)
                {
                    downloadUri = new Uri(url);
                    assetName = name;
                    assetSize = asset.TryGetProperty("size", out JsonElement sizeElement)
                                && sizeElement.TryGetInt64(out long parsedSize)
                        ? parsedSize
                        : 0;
                    sha256 = asset.TryGetProperty("digest", out JsonElement digestElement)
                        ? ExtractSha256(digestElement.GetString())
                        : null;
                }

                if (preferred)
                {
                    break;
                }
            }
        }

        return new ReleaseInfo
        {
            TagName = tag,
            Version = version,
            Notes = notes,
            DownloadUri = downloadUri,
            AssetName = assetName,
            AssetSizeBytes = assetSize,
            Sha256 = sha256,
        };
    }

    /// <summary>
    /// 从 "sha256:..." 形式的摘要中取出十六进制部分。
    /// </summary>
    private static string? ExtractSha256(string? digest)
    {
        const string prefix = "sha256:";
        if (string.IsNullOrEmpty(digest)
            || !digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return digest[prefix.Length..].Trim();
    }

    /// <summary>
    /// 计算文件 SHA-256。
    /// </summary>
    private static async Task<string> ComputeSha256Async(
        string path,
        CancellationToken cancellationToken)
    {
        await using FileStream stream = File.OpenRead(path);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }

    /// <summary>
    /// 创建更新模块专用的 HttpClient。
    /// </summary>
    /// <remarks>
    /// 超时统一由各方法的 linked token 控制：检查要求快速失败，
    /// 下载则允许慢速网络长时间传输，两者不能用同一个固定超时。
    /// </remarks>
    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        // GitHub API 要求请求带 User-Agent，缺失会直接返回 403
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LoadControl-Updater/1.0");
        return client;
    }
}
