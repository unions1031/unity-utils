// 네이티브에 넘길 널 종료 UTF-8 문자열을 할당하고 한꺼번에 해제합니다.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace UnityUtils.Voice.Native
{
    internal sealed class Utf8Strings : IDisposable
    {
        private readonly List<IntPtr> _pointers = new List<IntPtr>();

        // null이면 IntPtr.Zero(네이티브의 NULL)를 돌려줍니다.
        public IntPtr Add(string value)
        {
            if (value == null)
                return IntPtr.Zero;
            var bytes = Encoding.UTF8.GetBytes(value);
            var pointer = Marshal.AllocHGlobal(bytes.Length + 1);
            _pointers.Add(pointer);
            Marshal.Copy(bytes, 0, pointer, bytes.Length);
            Marshal.WriteByte(pointer, bytes.Length, 0);
            return pointer;
        }

        public static string Read(IntPtr pointer)
        {
            if (pointer == IntPtr.Zero)
                return null;
            var length = 0;
            while (Marshal.ReadByte(pointer, length) != 0)
                length++;
            var bytes = new byte[length];
            Marshal.Copy(pointer, bytes, 0, length);
            return Encoding.UTF8.GetString(bytes);
        }

        public void Dispose()
        {
            foreach (var pointer in _pointers)
                Marshal.FreeHGlobal(pointer);
            _pointers.Clear();
        }
    }
}
