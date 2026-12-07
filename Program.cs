namespace LoadControl
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            AppLog.Init();

            // 新版本 exe 以更新器参数启动时只做文件替换，不创建任何界面
            if (UpdateInstaller.TryRunApplyMode(args))
            {
                AppLog.Info("更新器完成文件替换，退出。");
                AppLog.Shutdown();
                return;
            }

            AppLog.Info("程序启动，版本 " + Application.ProductVersion + "，目录 " + AppContext.BaseDirectory);
            AppLog.Info("系统 " + Environment.OSVersion.VersionString
                        + "，64 位进程 " + Environment.Is64BitProcess
                        + "，日志文件 " + (AppLog.FilePath ?? "不可用"));

            // 界面异常默认会直接弹框结束进程，先落日志才能事后定位
            Application.ThreadException += (_, e) => AppLog.Error("界面线程未处理异常", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                AppLog.Error("后台线程未处理异常", e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (_, e) =>
                AppLog.Error("未观察的任务异常", e.Exception);

            ApplicationConfiguration.Initialize();

            // 上次更新遗留的安装包可能仍占用临时目录，启动时顺手清理
            UpdateInstaller.CleanupStaleDownloads();

            try
            {
                Application.Run(new Form1());
            }
            finally
            {
                AppLog.Info("程序退出");
                AppLog.Shutdown();
            }
        }
    }
}
