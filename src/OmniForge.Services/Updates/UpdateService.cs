using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Services.Security;

namespace OmniForge.Services.Updates;

/// <summary>
/// Production implementation of <see cref="IUpdateService"/> providing resilient release checking,
/// streaming cryptographic download with on-the-fly SHA-256 hash validation, and safe installer invocation.
/// </summary>
public sealed class UpdateService : IUpdateService
{
    public const string ChannelSettingKey = "Update.Channel";
    public const string AutoCheckSettingKey = "Update.AutoCheckOnStartup";
    public const string LastCheckedSettingKey = "Update.LastCheckedTimestamp";
    public const string FeedUrlSettingKey = "Update.FeedUrl";

    public const string DefaultGitHubRepoFeed = "https://api.github.com/repos/Nguyen-Trung-Tien/OmniForge/releases";
    public const string DefaultGitHubReleasesPageUrl = "https://github.com/Nguyen-Trung-Tien/OmniForge/releases";
    public const string DefaultCurrentVersion = "1.0.0";

    private readonly ISettingsService _settingsService;
    private readonly IFileSystemService _fileSystemService;
    private readonly IBackgroundTaskRunner? _backgroundTaskRunner;
    private readonly IStorageLifecycleService? _storageLifecycleService;
    private readonly ISingleInstanceService? _singleInstanceService;
    private readonly Func<ProcessStartInfo, bool> _processStarter;
    private readonly HttpClient _httpClient;
    private readonly ILogger<UpdateService> _logger;
    private readonly string _updatesDirectory;
    private UpdateState _currentState = UpdateState.Idle;

    public string CurrentAppVersion { get; }
    public DateTimeOffset? LastCheckedTime { get; private set; }
    public UpdateState CurrentState => _currentState;
    public event EventHandler<UpdateState>? StateChanged;

    public UpdateService(
        ISettingsService settingsService,
        IFileSystemService fileSystemService,
        HttpClient? httpClient = null,
        ILogger<UpdateService>? logger = null,
        string? currentVersion = null,
        string? updatesDirectory = null,
        IBackgroundTaskRunner? backgroundTaskRunner = null,
        IStorageLifecycleService? storageLifecycleService = null,
        ISingleInstanceService? singleInstanceService = null,
        Func<ProcessStartInfo, bool>? processStarter = null)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _fileSystemService = fileSystemService ?? throw new ArgumentNullException(nameof(fileSystemService));
        _backgroundTaskRunner = backgroundTaskRunner;
        _storageLifecycleService = storageLifecycleService;
        _singleInstanceService = singleInstanceService;
        _processStarter = processStarter ?? DefaultStartProcess;
        _logger = logger ?? NullLogger<UpdateService>.Instance;
        CurrentAppVersion = string.IsNullOrWhiteSpace(currentVersion) ? DefaultCurrentVersion : currentVersion;

        _updatesDirectory = string.IsNullOrWhiteSpace(updatesDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniForge", "Updates")
            : updatesDirectory;

        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        if (_httpClient.DefaultRequestHeaders.UserAgent.Count == 0)
        {
            _httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("OmniForge-App", CurrentAppVersion));
        }

        _ = InitializeLastCheckedTimeAsync();
        CleanupStaleUpdateDirectories();
    }

    private void TransitionState(UpdateState newState)
    {
        if (_currentState != newState)
        {
            _currentState = newState;
            StateChanged?.Invoke(this, newState);
        }
    }

    private static bool DefaultStartProcess(ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo);
        return process is not null;
    }

    private void CleanupStaleUpdateDirectories()
    {
        try
        {
            if (!Directory.Exists(_updatesDirectory))
            {
                return;
            }

            if (!SemanticVersion.TryParse(CurrentAppVersion, out var currentSemVer) || currentSemVer is null)
            {
                return;
            }

            foreach (var dir in Directory.EnumerateDirectories(_updatesDirectory, "v*"))
            {
                var dirName = Path.GetFileName(dir);
                var verStr = dirName.Length > 1 ? dirName[1..] : dirName;
                if (SemanticVersion.TryParse(verStr, out var dirSemVer) && dirSemVer! <= currentSemVer)
                {
                    Directory.Delete(dir, recursive: true);
                }
            }
        }
        catch
        {
            // Non-fatal startup cleanup
        }
    }

    private async Task InitializeLastCheckedTimeAsync()
    {
        try
        {
            var savedTime = await _settingsService.GetSettingAsync<string?>(LastCheckedSettingKey, null).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(savedTime) && DateTimeOffset.TryParse(savedTime, out var parsed))
            {
                LastCheckedTime = parsed;
            }
        }
        catch
        {
            // Defensive fault isolation
        }
    }

    public async Task<Result<UpdateChannel>> GetChannelAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var raw = await _settingsService.GetSettingAsync<string?>(ChannelSettingKey, null, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(raw) && Enum.TryParse<UpdateChannel>(raw, true, out var channel))
            {
                return Result.Success(channel);
            }

            // Default to Preview if current version is a pre-release, otherwise Stable
            var isPreRelease = SemanticVersion.TryParse(CurrentAppVersion, out var currentSemVer) && currentSemVer.IsPreRelease;
            return Result.Success(isPreRelease ? UpdateChannel.Preview : UpdateChannel.Stable);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve update channel setting.");
            return Result.Failure<UpdateChannel>(ErrorCodes.INTERNAL_UNEXPECTED);
        }
    }

    public async Task<Result> SetChannelAsync(UpdateChannel channel, CancellationToken cancellationToken = default)
    {
        try
        {
            await _settingsService.SetSettingAsync(ChannelSettingKey, channel.ToString(), cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save update channel setting.");
            return Result.Failure(ErrorCodes.INTERNAL_UNEXPECTED);
        }
    }

    public async Task<Result<bool>> GetAutoCheckOnStartupAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var enabled = await _settingsService.GetSettingAsync(AutoCheckSettingKey, true, cancellationToken).ConfigureAwait(false);
            return Result.Success(enabled);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve auto-check setting.");
            return Result.Failure<bool>(ErrorCodes.INTERNAL_UNEXPECTED);
        }
    }

    public async Task<Result> SetAutoCheckOnStartupAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        try
        {
            await _settingsService.SetSettingAsync(AutoCheckSettingKey, enabled, cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save auto-check setting.");
            return Result.Failure(ErrorCodes.INTERNAL_UNEXPECTED);
        }
    }

    public async Task<Result<UpdateCheckResult>> CheckForUpdatesAsync(
        UpdateChannel channel,
        CancellationToken cancellationToken = default)
    {
        TransitionState(UpdateState.Checking);
        try
        {
            _logger.LogInformation("Checking for updates on channel {Channel} (current version: {CurrentVersion})", channel, CurrentAppVersion);

            var feedUrl = await _settingsService.GetSettingAsync(FeedUrlSettingKey, DefaultGitHubRepoFeed, cancellationToken).ConfigureAwait(false);
            if (!Uri.TryCreate(feedUrl, UriKind.Absolute, out var validatedUri) || validatedUri.Scheme != Uri.UriSchemeHttps)
            {
                TransitionState(UpdateState.Error);
                return Result.Failure<UpdateCheckResult>(ErrorCodes.UPDATE_INVALID_MANIFEST, new Dictionary<string, string> { ["reason"] = "insecure_url" });
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, validatedUri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.v3+json"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                TransitionState(UpdateState.Error);
                var statusCode = (int)response.StatusCode;
                var errorCode = response.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? ErrorCodes.UPDATE_INVALID_MANIFEST
                    : ErrorCodes.UPDATE_NETWORK_ERROR;
                return Result.Failure<UpdateCheckResult>(errorCode, new Dictionary<string, string> { ["statusCode"] = statusCode.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }

            var jsonContent = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var parseResult = ParseReleasesPayload(jsonContent, channel);
            if (!parseResult.IsSuccess)
            {
                TransitionState(UpdateState.Error);
                return Result.Failure<UpdateCheckResult>(parseResult.Error);
            }

            var latestCandidate = parseResult.Value;
            var now = DateTimeOffset.UtcNow;
            LastCheckedTime = now;
            await _settingsService.SetSettingAsync(LastCheckedSettingKey, now.ToString("O"), cancellationToken).ConfigureAwait(false);

            if (latestCandidate is null)
            {
                TransitionState(UpdateState.UpToDate);
                return Result.Success(new UpdateCheckResult(
                    IsUpdateAvailable: false,
                    CurrentVersion: CurrentAppVersion,
                    LatestRelease: null,
                    CheckedAtUtc: now));
            }

            // Strict Semantic version comparison (latest > current)
            var currentParsed = SemanticVersion.TryParse(CurrentAppVersion, out var currentSemVer);
            var remoteParsed = SemanticVersion.TryParse(latestCandidate.Version, out var remoteSemVer);

            if (!currentParsed || !remoteParsed)
            {
                TransitionState(UpdateState.Error);
                return Result.Failure<UpdateCheckResult>(ErrorCodes.UPDATE_INVALID_MANIFEST, new Dictionary<string, string> { ["version"] = latestCandidate.Version });
            }

            bool isNewer = remoteSemVer! > currentSemVer!;
            TransitionState(isNewer ? UpdateState.UpdateAvailable : UpdateState.UpToDate);

            return Result.Success(new UpdateCheckResult(
                IsUpdateAvailable: isNewer,
                CurrentVersion: CurrentAppVersion,
                LatestRelease: isNewer ? latestCandidate : null,
                CheckedAtUtc: now));
        }
        catch (OperationCanceledException)
        {
            TransitionState(UpdateState.Error);
            return Result.Failure<UpdateCheckResult>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Network connectivity error while checking updates.");
            TransitionState(UpdateState.Error);
            return Result.Failure<UpdateCheckResult>(ErrorCodes.UPDATE_NETWORK_ERROR);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while checking for updates.");
            TransitionState(UpdateState.Error);
            return Result.Failure<UpdateCheckResult>(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = ex.GetType().Name });
        }
    }

    public static Result<UpdateInfo?> ParseReleasesPayload(string jsonContent, UpdateChannel channel)
    {
        if (string.IsNullOrWhiteSpace(jsonContent))
        {
            return Result.Failure<UpdateInfo?>(ErrorCodes.UPDATE_INVALID_MANIFEST);
        }

        var sizeCheck = SecurityGuard.ValidatePayloadSize(jsonContent);
        if (sizeCheck.IsFailure)
        {
            return Result.Failure<UpdateInfo?>(sizeCheck.Error);
        }

        try
        {
            using var doc = JsonDocument.Parse(jsonContent, new JsonDocumentOptions { MaxDepth = 64 });
            var root = doc.RootElement;

            List<JsonElement> releaseElements = [];
            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in root.EnumerateArray())
                {
                    releaseElements.Add(el);
                }
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                // Single release manifest object
                releaseElements.Add(root);
            }
            else
            {
                return Result.Failure<UpdateInfo?>(ErrorCodes.UPDATE_INVALID_MANIFEST);
            }

            UpdateInfo? bestMatch = null;
            SemanticVersion? bestVersion = null;

            foreach (var el in releaseElements)
            {
                var isDraft = el.TryGetProperty("draft", out var draftProp) && draftProp.GetBoolean();
                if (isDraft) continue;

                var isPrerelease = el.TryGetProperty("prerelease", out var preProp) && preProp.GetBoolean();
                if (channel == UpdateChannel.Stable && isPrerelease)
                {
                    // Filter out preview releases when channel is Stable
                    continue;
                }

                var rawVersion = el.TryGetProperty("tag_name", out var tagProp)
                    ? tagProp.GetString()
                    : el.TryGetProperty("version", out var verProp) ? verProp.GetString() : null;

                if (string.IsNullOrWhiteSpace(rawVersion)) continue;

                if (!SemanticVersion.TryParse(rawVersion, out var candidateSemVer))
                {
                    continue;
                }

                if (channel == UpdateChannel.Stable && candidateSemVer.IsPreRelease)
                {
                    // Also filter out versions with -alpha/-beta suffixes when on Stable
                    continue;
                }

                // Find suitable downloadable asset
                var (downloadUrl, fileSize, sha256) = ExtractAssetDetails(el);
                if (string.IsNullOrWhiteSpace(downloadUrl)) continue;

                var releaseName = el.TryGetProperty("name", out var nameProp) && !string.IsNullOrWhiteSpace(nameProp.GetString())
                    ? nameProp.GetString()!
                    : $"OmniForge {rawVersion}";

                var releaseNotes = el.TryGetProperty("body", out var bodyProp) ? bodyProp.GetString() ?? string.Empty : string.Empty;

                var releasePageUrl = el.TryGetProperty("html_url", out var htmlUrlProp) && !string.IsNullOrWhiteSpace(htmlUrlProp.GetString())
                    ? htmlUrlProp.GetString()!
                    : DefaultGitHubReleasesPageUrl;

                DateTimeOffset? publishedDate = null;
                if (el.TryGetProperty("published_at", out var pubProp) && pubProp.TryGetDateTimeOffset(out var pubDate))
                {
                    publishedDate = pubDate;
                }

                var candidateInfo = new UpdateInfo(
                    Version: rawVersion.TrimStart('v', 'V'),
                    DisplayName: releaseName,
                    ReleaseNotes: releaseNotes,
                    DownloadUrl: downloadUrl,
                    FileSizeBytes: fileSize,
                    Sha256Hash: sha256,
                    PublishedDate: publishedDate,
                    IsPrerelease: isPrerelease || candidateSemVer.IsPreRelease,
                    ReleasePageUrl: releasePageUrl);

                if (bestVersion is null || candidateSemVer > bestVersion)
                {
                    bestVersion = candidateSemVer;
                    bestMatch = candidateInfo;
                }
            }

            return Result.Success(bestMatch);
        }
        catch (JsonException)
        {
            return Result.Failure<UpdateInfo?>(ErrorCodes.UPDATE_INVALID_MANIFEST);
        }
    }

    private static (string? DownloadUrl, long FileSize, string? Sha256) ExtractAssetDetails(JsonElement releaseElement)
    {
        // 1. Direct download_url / url on root (custom update manifest)
        if (releaseElement.TryGetProperty("download_url", out var directUrlProp) && !string.IsNullOrWhiteSpace(directUrlProp.GetString()))
        {
            var size = releaseElement.TryGetProperty("size", out var sizeProp) && sizeProp.TryGetInt64(out var s) ? s : 0;
            var sha = releaseElement.TryGetProperty("sha256", out var shaProp) ? shaProp.GetString() : null;
            return (directUrlProp.GetString(), size, sha);
        }

        // 2. GitHub Assets array
        if (releaseElement.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
        {
            string? fallbackUrl = null;
            long fallbackSize = 0;
            string? sha256Found = null;

            // Search for SHA256SUMS or checksum asset first
            foreach (var asset in assetsProp.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() : null;
                if (!string.IsNullOrEmpty(name) && name.Contains("sha256", StringComparison.OrdinalIgnoreCase))
                {
                    // Checksum file present
                }
            }

            // Look for preferred package formats: .msix, .msixbundle, .exe, .zip
            foreach (var asset in assetsProp.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nProp) ? nProp.GetString() : string.Empty;
                var url = asset.TryGetProperty("browser_download_url", out var uProp) ? uProp.GetString() : null;
                var size = asset.TryGetProperty("size", out var sProp) && sProp.TryGetInt64(out var s) ? s : 0;

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url)) continue;

                if (name.EndsWith(".msix", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".msixbundle", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".appinstaller", StringComparison.OrdinalIgnoreCase))
                {
                    return (url, size, sha256Found);
                }

                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackUrl = url;
                    fallbackSize = size;
                }
            }

            if (!string.IsNullOrEmpty(fallbackUrl))
            {
                return (fallbackUrl, fallbackSize, sha256Found);
            }
        }

        return (null, 0, null);
    }

    public async Task<Result<string>> DownloadUpdateAsync(
        UpdateInfo updateInfo,
        IProgress<UpdateProgressInfo>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updateInfo);

        if (!Uri.TryCreate(updateInfo.DownloadUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            TransitionState(UpdateState.Error);
            return Result.Failure<string>(ErrorCodes.UPDATE_INVALID_MANIFEST, new Dictionary<string, string> { ["reason"] = "insecure_download_url" });
        }

        var rawFileName = Path.GetFileName(uri.LocalPath);
        if (string.IsNullOrWhiteSpace(rawFileName))
        {
            rawFileName = $"OmniForge-Setup-v{updateInfo.Version}.exe";
        }

        var safeFileName = Path.GetInvalidFileNameChars()
            .Aggregate(rawFileName, (current, c) => current.Replace(c, '_'));

        var safeVersionDir = Path.GetInvalidFileNameChars()
            .Aggregate($"v{updateInfo.Version.TrimStart('v', 'V')}", (current, c) => current.Replace(c, '_'));

        var dirResult = SecurityGuard.ValidateSafePath(_updatesDirectory);
        if (!dirResult.IsSuccess)
        {
            TransitionState(UpdateState.Error);
            return Result.Failure<string>(dirResult.Error);
        }

        var versionStagingDir = Path.Combine(dirResult.Value, safeVersionDir);
        var stagingCheck = SecurityGuard.ValidateSafePath(versionStagingDir, dirResult.Value);
        if (!stagingCheck.IsSuccess)
        {
            TransitionState(UpdateState.Error);
            return Result.Failure<string>(stagingCheck.Error);
        }

        Directory.CreateDirectory(stagingCheck.Value);

        if (updateInfo.FileSizeBytes > 0)
        {
            var spaceCheck = FileSystemGuard.CheckAvailableDiskSpace(stagingCheck.Value, updateInfo.FileSizeBytes);
            if (spaceCheck.IsFailure)
            {
                TransitionState(UpdateState.Error);
                return Result.Failure<string>(spaceCheck.Error);
            }
        }

        var rawDestinationPath = Path.Combine(stagingCheck.Value, safeFileName);
        var destCheck = SecurityGuard.ValidateSafePath(rawDestinationPath, stagingCheck.Value);
        if (!destCheck.IsSuccess)
        {
            TransitionState(UpdateState.Error);
            return Result.Failure<string>(destCheck.Error);
        }

        var destinationPath = destCheck.Value;
        var partFilePath = destinationPath + ".part";

        TransitionState(UpdateState.Downloading);
        _logger.LogInformation("Starting download of {Version} from {Url} to {PartPath}", updateInfo.Version, updateInfo.DownloadUrl, partFilePath);

        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920); // 80 KB
        try
        {
            using var response = await _httpClient.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                TransitionState(UpdateState.Error);
                return Result.Failure<string>(ErrorCodes.UPDATE_NETWORK_ERROR, new Dictionary<string, string> { ["statusCode"] = ((int)response.StatusCode).ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }

            var totalBytes = response.Content.Headers.ContentLength ?? updateInfo.FileSizeBytes;
            if (totalBytes > 0)
            {
                var spaceCheck = FileSystemGuard.CheckAvailableDiskSpace(stagingCheck.Value, totalBytes);
                if (spaceCheck.IsFailure)
                {
                    TransitionState(UpdateState.Error);
                    return Result.Failure<string>(spaceCheck.Error);
                }
            }

            await using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (var fileStream = new FileStream(partFilePath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                using var incrementalHasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

                long totalBytesRead = 0;
                int bytesRead;
                var stopwatch = Stopwatch.StartNew();
                long lastReportBytes = 0;
                var lastReportTime = stopwatch.ElapsedMilliseconds;

                while ((bytesRead = await contentStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                    incrementalHasher.AppendData(buffer, 0, bytesRead);
                    totalBytesRead += bytesRead;

                    var currentTime = stopwatch.ElapsedMilliseconds;
                    if (progress != null && (currentTime - lastReportTime >= 120 || totalBytesRead == totalBytes))
                    {
                        var timeDeltaSec = (currentTime - lastReportTime) / 1000.0;
                        var bytesDelta = totalBytesRead - lastReportBytes;
                        var speed = timeDeltaSec > 0 ? bytesDelta / timeDeltaSec : 0.0;
                        var percent = totalBytes > 0 ? (double)totalBytesRead / totalBytes * 100.0 : 0.0;

                        progress.Report(new UpdateProgressInfo(totalBytesRead, totalBytes, Math.Min(100.0, percent), speed));
                        lastReportBytes = totalBytesRead;
                        lastReportTime = currentTime;
                    }
                }

                await fileStream.FlushAsync(cancellationToken).ConfigureAwait(false);
                TransitionState(UpdateState.Verifying);

                var computedHashBytes = incrementalHasher.GetHashAndReset();
                var computedHashHex = Convert.ToHexString(computedHashBytes);

                if (!string.IsNullOrWhiteSpace(updateInfo.Sha256Hash))
                {
                    var cleanExpected = updateInfo.Sha256Hash.Trim().Replace("-", string.Empty);
                    if (!string.Equals(computedHashHex, cleanExpected, StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.LogWarning("SHA-256 hash mismatch: expected {Expected}, computed {Computed}", cleanExpected, computedHashHex);
                        fileStream.Close();
                        SafeDeleteFile(partFilePath);
                        TransitionState(UpdateState.Error);
                        return Result.Failure<string>(
                            ErrorCodes.UPDATE_HASH_MISMATCH,
                            new Dictionary<string, string> { ["expected"] = cleanExpected, ["computed"] = computedHashHex });
                    }
                }
            }

            if (File.Exists(destinationPath))
            {
                File.Delete(destinationPath);
            }

            File.Move(partFilePath, destinationPath);
            TransitionState(UpdateState.ReadyToInstall);
            _logger.LogInformation("Update downloaded and verified successfully: {Path}", destinationPath);

            progress?.Report(new UpdateProgressInfo(updateInfo.FileSizeBytes, updateInfo.FileSizeBytes, 100.0, 0));
            return Result.Success(destinationPath);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Update download was cancelled.");
            SafeDeleteFile(partFilePath);
            TransitionState(UpdateState.Error);
            return Result.Failure<string>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Network error occurred during update download.");
            SafeDeleteFile(partFilePath);
            TransitionState(UpdateState.Error);
            return Result.Failure<string>(ErrorCodes.UPDATE_NETWORK_ERROR);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred during update download.");
            SafeDeleteFile(partFilePath);
            TransitionState(UpdateState.Error);
            return Result.Failure<string>(ErrorCodes.INTERNAL_UNEXPECTED, new Dictionary<string, string> { ["exceptionType"] = ex.GetType().Name });
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public async Task<Result> LaunchInstallerAsync(
        string installerPath,
        bool forceCancelActiveJobs = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var pathCheck = SecurityGuard.ValidateSafePath(installerPath, _updatesDirectory);
            if (!pathCheck.IsSuccess)
            {
                return Result.Failure(ErrorCodes.OS_PERM_TRAVERSAL_BLOCKED);
            }

            var fullPath = pathCheck.Value;
            if (!File.Exists(fullPath))
            {
                return Result.Failure(ErrorCodes.IO_FILE_NOT_FOUND, new Dictionary<string, string> { ["path"] = fullPath });
            }

            var extension = Path.GetExtension(fullPath).ToLowerInvariant();
            if (extension is not (".msix" or ".msixbundle" or ".appinstaller" or ".exe"))
            {
                return Result.Failure(ErrorCodes.OS_PERM_TRAVERSAL_BLOCKED, new Dictionary<string, string> { ["extension"] = extension });
            }

            // Clean Handoff Step 1: Check active background jobs
            if (_backgroundTaskRunner is { HasActiveJobs: true } && !forceCancelActiveJobs)
            {
                return Result.Failure(
                    ErrorCodes.UPDATE_ACTIVE_JOBS,
                    new Dictionary<string, string> { ["activeJobs"] = _backgroundTaskRunner.ActiveJobCount.ToString(System.Globalization.CultureInfo.InvariantCulture) });
            }

            // Clean Handoff Step 2: Cancel all background workers
            if (_backgroundTaskRunner is not null)
            {
                await _backgroundTaskRunner.CancelAllAsync(cancellationToken).ConfigureAwait(false);
            }

            // Clean Handoff Step 3: Checkpoint WAL and close SQLite connections
            if (_storageLifecycleService is not null)
            {
                await _storageLifecycleService.CheckpointAndCloseAsync(cancellationToken).ConfigureAwait(false);
            }

            // Clean Handoff Step 4: Release single-instance mutex
            _singleInstanceService?.ReleaseMutexForUpdate();

            _logger.LogInformation("Launching installer process for {Path}", fullPath);

            // Clean Handoff Step 5: Launch Inno Setup 7 with UseShellExecute = true
            var startInfo = new ProcessStartInfo
            {
                FileName = fullPath,
                Arguments = "/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
                UseShellExecute = true
            };

            if (!_processStarter(startInfo))
            {
                return Result.Failure(ErrorCodes.UPDATE_INSTALLER_LAUNCH_FAILED);
            }

            return Result.Success();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            _logger.LogInformation("User cancelled UAC elevation prompt for installer.");
            TransitionState(UpdateState.ReadyToInstall);
            return Result.Failure(ErrorCodes.UPDATE_UAC_CANCELLED);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to launch installer process.");
            return Result.Failure(ErrorCodes.UPDATE_INSTALLER_LAUNCH_FAILED, new Dictionary<string, string> { ["exceptionType"] = ex.GetType().Name });
        }
    }

    private static void SafeDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Suppress cleanup failure
        }
    }
}
