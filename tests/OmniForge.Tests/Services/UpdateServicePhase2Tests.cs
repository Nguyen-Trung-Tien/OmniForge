using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Services;
using OmniForge.Services.Lifecycle;
using OmniForge.Services.Settings;
using OmniForge.Services.Updates;

namespace OmniForge.Tests.Services;

public sealed class UpdateServicePhase2Tests : IDisposable
{
    private readonly string _tempDir;
    private readonly SettingsService _settingsService;
    private readonly FileSystemService _fileSystemService;

    public UpdateServicePhase2Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "OmniForge_UpdateP2Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _fileSystemService = new FileSystemService();
        var localSettings = new LocalSettingsService(Path.Combine(_tempDir, "settings.json"));
        _settingsService = new SettingsService(localSettings);
    }

    [Fact]
    public async Task StateMachine_CheckDownloadVerify_ShouldEmitExpectedStates()
    {
        var payload = Encoding.UTF8.GetBytes("InnoSetup7BinaryPayload");
        var hash = Convert.ToHexString(SHA256.HashData(payload));

        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(payload)
        });
        using var client = new HttpClient(handler);

        var service = new UpdateService(
            _settingsService,
            _fileSystemService,
            httpClient: client,
            currentVersion: "0.1.0-alpha",
            updatesDirectory: _tempDir);

        var observedStates = new List<UpdateState>();
        service.StateChanged += (_, state) => observedStates.Add(state);

        var info = new UpdateInfo(
            Version: "0.2.0",
            DisplayName: "OmniForge v0.2.0",
            ReleaseNotes: "Phase 2",
            DownloadUrl: "https://updates.omniforge.dev/OmniForge-Setup-v0.2.0.exe",
            FileSizeBytes: payload.Length,
            Sha256Hash: hash);

        var downloadResult = await service.DownloadUpdateAsync(info);
        Assert.True(downloadResult.IsSuccess);
        Assert.Equal(UpdateState.ReadyToInstall, service.CurrentState);
        Assert.Contains(UpdateState.Downloading, observedStates);
        Assert.Contains(UpdateState.Verifying, observedStates);
        Assert.Contains(UpdateState.ReadyToInstall, observedStates);
        Assert.True(File.Exists(downloadResult.Value));
        Assert.Empty(Directory.GetFiles(_tempDir, "*.part", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task LaunchInstallerAsync_ActiveJobsWithoutForce_ShouldReturnUpdateActiveJobs()
    {
        var installerPath = Path.Combine(_tempDir, "v0.2.0", "OmniForge-Setup-v0.2.0.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(installerPath)!);
        await File.WriteAllBytesAsync(installerPath, [1, 2, 3]);

        using var runner = new BackgroundTaskRunner(maxConcurrency: 2);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var runningJob = runner.RunAsync<int>("Checksum", async (_, ct) =>
        {
            started.SetResult();
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return Result.Success(1);
        });
        await started.Task;

        var service = new UpdateService(
            _settingsService,
            _fileSystemService,
            currentVersion: "0.1.0-alpha",
            updatesDirectory: _tempDir,
            backgroundTaskRunner: runner,
            processStarter: _ => true);

        var blockedResult = await service.LaunchInstallerAsync(installerPath, forceCancelActiveJobs: false);
        Assert.True(blockedResult.IsFailure);
        Assert.Equal(ErrorCodes.UPDATE_ACTIVE_JOBS, blockedResult.Error.Code);

        await runner.CancelAllAsync();
        await runningJob;
    }

    [Fact]
    public async Task LaunchInstallerAsync_UacCancelled1223_ShouldReturnUpdateUacCancelledAndKeepReadyToInstall()
    {
        var installerPath = Path.Combine(_tempDir, "v0.2.0", "OmniForge-Setup-v0.2.0.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(installerPath)!);
        await File.WriteAllBytesAsync(installerPath, [1, 2, 3]);

        ProcessStartInfo? capturedStartInfo = null;
        var storageStub = new StubStorageLifecycleService();
        var mutexStub = new StubSingleInstanceService();

        var service = new UpdateService(
            _settingsService,
            _fileSystemService,
            currentVersion: "0.1.0-alpha",
            updatesDirectory: _tempDir,
            storageLifecycleService: storageStub,
            singleInstanceService: mutexStub,
            processStarter: info =>
            {
                capturedStartInfo = info;
                throw new Win32Exception(1223, "The operation was canceled by the user.");
            });

        var result = await service.LaunchInstallerAsync(installerPath, forceCancelActiveJobs: true);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.UPDATE_UAC_CANCELLED, result.Error.Code);
        Assert.Equal(UpdateState.ReadyToInstall, service.CurrentState);
        Assert.True(storageStub.Checkpointed);
        Assert.True(mutexStub.MutexReleased);
        Assert.NotNull(capturedStartInfo);
        Assert.True(capturedStartInfo!.UseShellExecute);
        Assert.Equal("/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS", capturedStartInfo.Arguments);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup
        }
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }

    private sealed class StubStorageLifecycleService : IStorageLifecycleService
    {
        public bool Checkpointed { get; private set; }
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CheckpointAndCloseAsync(CancellationToken cancellationToken = default)
        {
            Checkpointed = true;
            return Task.CompletedTask;
        }
    }

    private sealed class StubSingleInstanceService : ISingleInstanceService
    {
        public bool IsPrimaryInstance => true;
        public bool MutexReleased { get; private set; }
        public bool TryAcquire() => true;
        public bool ActivateExistingInstance() => true;
        public void ReleaseMutexForUpdate() => MutexReleased = true;
        public void Dispose() { }
    }
}
