using System.Globalization;
using System.Text;

namespace LoadControl;

/// <summary>
/// 轻量文件日志：每次启动在 exe 同级的 logs 目录新建一个以启动时间命名的 txt，
/// 并在启动时清理超过保留期的历史日志。
/// 所有写入都吞掉异常——日志本身出问题不能反过来拖垮主流程。
/// </summary>
internal static class AppLog
{
    private const int RetentionDays = 7;
    private const string FileNameFormat = "yyyyMMddHHmmss";
    private const string LineTimeFormat = "yyyy-MM-dd HH:mm:ss.fff";

    /// <summary>
    /// 串行化多线程写入，避免界面线程与斜坡定时器同时写导致行内容交错。
    /// </summary>
    private static readonly object Sync = new();

    private static StreamWriter? _writer;

    /// <summary>本次运行的日志文件完整路径；初始化失败时为 null。</summary>
    public static string? FilePath { get; private set; }

    /// <summary>
    /// 创建本次运行的日志文件，并清理过期日志。
    /// </summary>
    public static void Init()
    {
        lock (Sync)
        {
            try
            {
                string directory = Path.Combine(AppContext.BaseDirectory, "logs");
                Directory.CreateDirectory(directory);
                CleanupExpired(directory);

                string fileName = DateTime.Now.ToString(FileNameFormat, CultureInfo.InvariantCulture) + ".txt";
                FilePath = Path.Combine(directory, fileName);

                // AutoFlush 保证程序异常退出时也能留下最后几条日志，排查现场比性能更重要
                _writer = new StreamWriter(FilePath, append: false, new UTF8Encoding(false))
                {
                    AutoFlush = true,
                };
            }
            catch (Exception)
            {
                // 安装目录只读、磁盘满等情况放弃记录，程序仍可正常使用
                _writer = null;
                FilePath = null;
            }
        }
    }

    /// <summary>记录普通运行信息。</summary>
    public static void Info(string message)
    {
        Write("INFO", message);
    }

    /// <summary>记录可恢复的异常情况。</summary>
    public static void Warn(string message)
    {
        Write("WARN", message);
    }

    /// <summary>记录错误，附带异常类型与消息。</summary>
    public static void Error(string message, Exception? exception = null)
    {
        Write("ERROR", exception is null ? message : message + " | " + Describe(exception));
    }

    /// <summary>
    /// 刷新并关闭日志文件，仅在程序退出时调用。
    /// </summary>
    public static void Shutdown()
    {
        lock (Sync)
        {
            try
            {
                _writer?.Dispose();
            }
            catch (Exception)
            {
                // 关闭失败已无补救手段，忽略即可
            }

            _writer = null;
        }
    }

    /// <summary>
    /// 把异常压成一行，避免多行堆栈把日志文件撑爆。
    /// </summary>
    private static string Describe(Exception exception)
    {
        return exception.GetType().Name + ": " + exception.Message.ReplaceLineEndings(" ");
    }

    /// <summary>
    /// 追加一行日志。写失败后停止后续记录，防止磁盘异常时每条日志都抛异常。
    /// </summary>
    private static void Write(string level, string message)
    {
        lock (Sync)
        {
            if (_writer is null)
            {
                return;
            }

            try
            {
                string stamp = DateTime.Now.ToString(LineTimeFormat, CultureInfo.InvariantCulture);
                _writer.WriteLine(stamp + " [" + level.PadRight(5) + "] " + message);
            }
            catch (Exception)
            {
                _writer = null;
            }
        }
    }

    /// <summary>
    /// 删除 7 天前的日志。只处理符合本程序命名规则的 txt，避免误删用户放在该目录的其他文件。
    /// </summary>
    private static void CleanupExpired(string directory)
    {
        DateTime threshold = DateTime.Now.AddDays(-RetentionDays);
        foreach (string file in Directory.EnumerateFiles(directory, "*.txt"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!DateTime.TryParseExact(
                    name,
                    FileNameFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime stamp))
            {
                continue;
            }

            if (stamp >= threshold)
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch (Exception)
            {
                // 文件被占用时留到下次启动再清
            }
        }
    }
}
