using System;
using System.IO;

namespace EmbeddedGPT.Core.Helpers;

/// <summary>
/// 文件日志工具 - 将日志写入本地文件，方便内网调试
/// 日志路径：%APPDATA%\EmbeddedGPT\Logs\MaasLog_yyyyMMdd.txt
/// </summary>
public static class FileLogger
{
    private static readonly string LogDirectory;
    private static readonly string LogFilePath;
    private static readonly object LockObj = new object();

    static FileLogger()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        LogDirectory = Path.Combine(appData, "EmbeddedGPT", "Logs");
        
        if (!Directory.Exists(LogDirectory))
        {
            Directory.CreateDirectory(LogDirectory);
        }
        
        var dateStr = DateTime.Now.ToString("yyyyMMdd");
        LogFilePath = Path.Combine(LogDirectory, $"MaasLog_{dateStr}.txt");
    }

    public static void Info(string message)
    {
        WriteLog("INFO", message);
    }

    public static void Error(string message)
    {
        WriteLog("ERROR", message);
    }

    public static void Debug(string message)
    {
        WriteLog("DEBUG", message);
    }

    public static void Warn(string message)
    {
        WriteLog("WARN", message);
    }

    private static void WriteLog(string level, string message)
    {
        try
        {
            lock (LockObj)
            {
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                var logLine = $"[{timestamp}] [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(LogFilePath, logLine);
            }
        }
        catch
        {
            // 静默失败，避免影响主流程
        }
    }

    public static string GetLogFilePath()
    {
        return LogFilePath;
    }
}
