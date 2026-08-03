using System;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// A decoded image as a straight-alpha BGRA byte buffer, 4 bytes per pixel.
    /// </summary>
    /// <remarks>
    /// Deliberately a plain buffer rather than a platform bitmap type. It's what lets the
    /// compositing maths be pure, unit-testable code that runs anywhere, with the
    /// platform-specific decode/encode confined to <see cref="IImageCodec"/>.
    ///
    /// BGRA is the byte order System.Drawing's <c>Format32bppArgb</c> hands back on
    /// little-endian, so the Windows codec needs no channel shuffling.
    /// </remarks>
    public class RawImage
    {
        public const int BytesPerPixel = 4;

        public int Width { get; }

        public int Height { get; }

        /// <summary>BGRA pixels, row-major, stride = Width * 4.</summary>
        public byte[] Pixels { get; }

        public int Stride => Width * BytesPerPixel;

        public RawImage(int width, int height, byte[] pixels)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width));
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height));
            }

            if (pixels == null)
            {
                throw new ArgumentNullException(nameof(pixels));
            }

            var expected = width * height * BytesPerPixel;
            if (pixels.Length != expected)
            {
                throw new ArgumentException(
                    $"Expected {expected} bytes for {width}x{height}, got {pixels.Length}.",
                    nameof(pixels));
            }

            Width = width;
            Height = height;
            Pixels = pixels;
        }

        public static RawImage Empty(int width, int height)
        {
            return new RawImage(width, height, new byte[width * height * BytesPerPixel]);
        }

        public int OffsetOf(int x, int y)
        {
            return (y * Width + x) * BytesPerPixel;
        }
    }
}
