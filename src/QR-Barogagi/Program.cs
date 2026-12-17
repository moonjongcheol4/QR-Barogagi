using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace QrBarogagi
{
    /// <summary>
    /// 프로그램 시작점.
    /// QR 인식 라이브러리(zxing.dll)가 exe 안에 내장되어 있으므로,
    /// 프로그램이 그 DLL을 찾을 때 exe 내부에서 꺼내 주는 역할도 여기서 한다.
    /// 덕분에 exe 파일 하나만 있으면 실행된다.
    /// </summary>
    internal static class Program
    {
        private static Assembly _zxing;

        [STAThread]
        private static void Main()
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbeddedAssembly;
            Run();
        }

        // Main 안에서 직접 MainForm을 만들면 zxing을 먼저 찾으려 할 수 있어 별도 메서드로 분리
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Run()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(SamTheme.On);
            Application.Run(new QrContext(new MainForm()));
        }

        /// <summary>창을 닫아도 띄워 둔 QR이 있으면 남겨 두고, 마지막 QR이 사라질 때 프로그램을 끝낸다.</summary>
        private class QrContext : ApplicationContext
        {
            public QrContext(Form main) : base(main) { }

            protected override void OnMainFormClosed(object sender, EventArgs e)
            {
                // 남은 QR에게 주인 자리를 넘긴다. 그 QR이 닫히면 다시 여기로 온다.
                var next = FloatingQr.AnyOpen(sender);
                if (next != null) MainForm = next;
                else base.OnMainFormClosed(sender, e);
            }
        }

        private static Assembly ResolveEmbeddedAssembly(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name).Name;
            if (!string.Equals(name, "zxing", StringComparison.OrdinalIgnoreCase))
                return null;

            if (_zxing != null)
                return _zxing;

            using (var stream = typeof(Program).Assembly.GetManifestResourceStream("zxing.dll"))
            {
                if (stream == null)
                    return null;
                var buffer = new byte[stream.Length];
                var read = 0;
                while (read < buffer.Length)
                {
                    var n = stream.Read(buffer, read, buffer.Length - read);
                    if (n <= 0) break;
                    read += n;
                }
                _zxing = Assembly.Load(buffer);
                return _zxing;
            }
        }
    }
}
