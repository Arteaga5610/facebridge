using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FaceBridge
{
    public static class NativeLoader
    {
        [DllImport("kernel32", SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        public static void Setup()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;   // ...\bin\Debug\net8.0\
            var sdkDir  = Path.Combine(baseDir, "HCNetSDK");

            Console.WriteLine("BaseDir: " + baseDir);
            Console.WriteLine("SDKDir:  " + sdkDir);

            SetDllDirectory(sdkDir);

            var path = Environment.GetEnvironmentVariable("PATH") ?? "";
            Environment.SetEnvironmentVariable("PATH", sdkDir + ";" + path);
        }
    }
}
