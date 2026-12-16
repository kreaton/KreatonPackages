using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KreatonPackages;

/// <summary>
/// A file's icon at a given size, the way Explorer draws it (IShellItemImageFactory), with its transparency kept.
/// Used for programs the store page has no icon for: their installed exe carries the real one.
/// </summary>
public static class ShellIcon
{
    public static ImageSource? Load(string path, int size = 96)
    {
        IntPtr hbitmap = IntPtr.Zero;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory) != 0 || factory == null) return null;
            try
            {
                if (factory.GetImage(new SIZE { cx = size, cy = size }, SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK, out hbitmap) != 0) return null;
            }
            finally { Marshal.ReleaseComObject(factory); }

            var dib = new DIBSECTION();
            if (GetObject(hbitmap, Marshal.SizeOf<DIBSECTION>(), ref dib) == 0 || dib.dsBm.bmBits == IntPtr.Zero || dib.dsBm.bmBitsPixel != 32)
                return null;
            int w = dib.dsBm.bmWidth, h = dib.dsBm.bmHeight, stride = w * 4;
            var pixels = new byte[stride * h];
            Marshal.Copy(dib.dsBm.bmBits, pixels, 0, pixels.Length);
            if (dib.dsBmih.biHeight > 0)   // bottom-up rows: flip them
            {
                var row = new byte[stride];
                for (int y = 0; y < h / 2; y++)
                {
                    Buffer.BlockCopy(pixels, y * stride, row, 0, stride);
                    Buffer.BlockCopy(pixels, (h - 1 - y) * stride, pixels, y * stride, stride);
                    Buffer.BlockCopy(row, 0, pixels, (h - 1 - y) * stride, stride);
                }
            }
            var image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);   // the shell premultiplies
            image.Freeze();
            return image;
        }
        catch (Exception) { return null; }
        finally
        {
            if (hbitmap != IntPtr.Zero) DeleteObject(hbitmap);
        }
    }

    const int SIIGBF_BIGGERSIZEOK = 0x1, SIIGBF_ICONONLY = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    struct SIZE { public int cx, cy; }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAP
    {
        public int bmType, bmWidth, bmHeight, bmWidthBytes;
        public ushort bmPlanes, bmBitsPixel;
        public IntPtr bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public ushort biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DIBSECTION
    {
        public BITMAP dsBm;
        public BITMAPINFOHEADER dsBmih;
        public uint dsBitfield0, dsBitfield1, dsBitfield2;
        public IntPtr dshSection;
        public int dsOffset;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? factory);

    [DllImport("gdi32.dll")]
    static extern int GetObject(IntPtr h, int size, ref DIBSECTION dib);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr h);
}
