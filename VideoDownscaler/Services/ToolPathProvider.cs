using System;
using System.IO;
using ScreenShotManager.VideoDownscaler.Services.Interfaces;

namespace ScreenShotManager.VideoDownscaler.Services;

/// <summary>
/// Locates the bundled FFmpeg/FFprobe binaries in the <c>Tools\</c> folder next to the exe.
/// </summary>
public sealed class ToolPathProvider : IToolPathProvider
{
    private const string ToolsFolder = "Tools";

    public ToolPathProvider()
    {
        FFmpegPath = Resolve("ffmpeg.exe");
        FFprobePath = Resolve("ffprobe.exe");
    }

    public string FFmpegPath { get; }

    public string FFprobePath { get; }

    public bool ToolsAvailable => File.Exists(FFmpegPath) && File.Exists(FFprobePath);

    // Only next to the exe: never parent folders, which other local accounts may be able to write
    // (e.g. C:\Tools). The build copies Tools\ to the output folder, so this works in development too.
    private static string Resolve(string exeName) => Path.Combine(AppContext.BaseDirectory, ToolsFolder, exeName);
}
