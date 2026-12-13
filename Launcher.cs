using System.Diagnostics;

var psi = new ProcessStartInfo(
    "dotnet",
    "run --project src\\OmniForge.App\\OmniForge.App.csproj -c Debug -p:Platform=x64")
{
    UseShellExecute = false
};

using var process = Process.Start(psi);
if (process is null)
{
    return 1;
}

process.WaitForExit();
return process.ExitCode;
