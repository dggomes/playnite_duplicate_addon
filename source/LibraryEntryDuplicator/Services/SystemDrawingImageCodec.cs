using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// <see cref="IImageCodec"/> on GDI+. Windows only, which is why it sits behind an
    /// interface — everything above it is platform-neutral and unit-tested.
    /// </summary>
    public class SystemDrawingImageCodec : IImageCodec
    {
        public RawImage Decode(string path)
        {
            using (var source = LoadBitmap(path))
            {
                return ToRaw(source);
            }
        }

        public RawImage DecodeScaled(string path, int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Scaled size must be positive.");
            }

            using (var source = LoadBitmap(path))
            using (var scaled = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (var graphics = Graphics.FromImage(scaled))
                {
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.SmoothingMode = SmoothingMode.HighQuality;

                    // SourceCopy preserves the badge's alpha instead of blending it against
                    // the new bitmap's transparent background.
                    using (var attributes = new ImageAttributes())
                    {
                        attributes.SetWrapMode(WrapMode.TileFlipXY);
                        graphics.DrawImage(
                            source,
                            new Rectangle(0, 0, width, height),
                            0, 0, source.Width, source.Height,
                            GraphicsUnit.Pixel,
                            attributes);
                    }
                }

                return ToRaw(scaled);
            }
        }

        public void EncodeJpeg(RawImage image, string path, int quality)
        {
            if (image == null)
            {
                throw new ArgumentNullException(nameof(image));
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (var bitmap = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb))
            {
                var data = bitmap.LockBits(
                    new Rectangle(0, 0, image.Width, image.Height),
                    ImageLockMode.WriteOnly,
                    PixelFormat.Format32bppArgb);
                try
                {
                    CopyRows(image, data, toBitmap: true);
                }
                finally
                {
                    bitmap.UnlockBits(data);
                }

                // JPEG has no alpha channel. Flatten onto black explicitly rather than
                // letting the encoder decide.
                using (var flattened = new Bitmap(image.Width, image.Height, PixelFormat.Format24bppRgb))
                {
                    using (var graphics = Graphics.FromImage(flattened))
                    {
                        graphics.Clear(Color.Black);
                        graphics.CompositingMode = CompositingMode.SourceOver;
                        graphics.DrawImageUnscaled(bitmap, 0, 0);
                    }

                    var encoder = ImageCodecInfo.GetImageEncoders()
                        .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    if (encoder == null)
                    {
                        throw new InvalidOperationException("No JPEG encoder is available.");
                    }

                    using (var parameters = new EncoderParameters(1))
                    {
                        parameters.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
                        flattened.Save(path, encoder, parameters);
                    }
                }
            }
        }

        /// <summary>
        /// Loads into a detached 32bpp bitmap so the source file handle is released and the
        /// pixel format is known regardless of what was on disk.
        /// </summary>
        private static Bitmap LoadBitmap(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Image not found.", path);
            }

            // Read via a stream and copy, so Image.FromFile doesn't keep the file locked.
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read))
            using (var original = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true))
            {
                var copy = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);
                using (var graphics = Graphics.FromImage(copy))
                {
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.DrawImage(original, 0, 0, original.Width, original.Height);
                }

                return copy;
            }
        }

        private static RawImage ToRaw(Bitmap bitmap)
        {
            var data = bitmap.LockBits(
                new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                var image = RawImage.Empty(bitmap.Width, bitmap.Height);
                CopyRows(image, data, toBitmap: false);
                return image;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        /// <summary>
        /// Moves pixels between a <see cref="RawImage"/> and locked bitmap bits, one row at a
        /// time — GDI+ strides are padded and rarely equal width * 4.
        /// </summary>
        private static void CopyRows(RawImage image, BitmapData data, bool toBitmap)
        {
            for (var y = 0; y < image.Height; y++)
            {
                var scan = IntPtr.Add(data.Scan0, y * data.Stride);
                var offset = y * image.Stride;

                if (toBitmap)
                {
                    System.Runtime.InteropServices.Marshal.Copy(image.Pixels, offset, scan, image.Stride);
                }
                else
                {
                    System.Runtime.InteropServices.Marshal.Copy(scan, image.Pixels, offset, image.Stride);
                }
            }
        }
    }
}
