using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace CLISimplified.Classes
{
    public static class CpuHelper
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        private static ulong _prevIdle, _prevKernel, _prevUser;

        private static ulong ToUlong(FILETIME ft) =>
            ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;

        public static double GetCpuUsage()
        {
            GetSystemTimes(out var idle, out var kernel, out var user);

            ulong currIdle = ToUlong(idle);
            ulong currKernel = ToUlong(kernel);
            ulong currUser = ToUlong(user);

            ulong diffIdle = currIdle - _prevIdle;
            ulong diffKernel = currKernel - _prevKernel;
            ulong diffUser = currUser - _prevUser;

            _prevIdle = currIdle;
            _prevKernel = currKernel;
            _prevUser = currUser;

            ulong total = diffKernel + diffUser;
            if (total == 0) return 0;

            return (double)(total - diffIdle) / total;
        }
    }
}
