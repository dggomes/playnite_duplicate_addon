using System;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Porter-Duff source-over compositing on straight-alpha BGRA buffers.
    /// </summary>
    /// <remarks>
    /// Pure integer maths, no platform dependency — which is the point. This is the part of
    /// cover badging most likely to be subtly wrong, so it's kept isolated and exhaustively
    /// unit-tested rather than buried inside a GDI+ call.
    /// </remarks>
    public static class AlphaCompositor
    {
        /// <summary>
        /// Draws <paramref name="source"/> over <paramref name="destination"/> at
        /// (<paramref name="x"/>, <paramref name="y"/>), mutating the destination in place.
        /// </summary>
        /// <remarks>
        /// Regions of the source falling outside the destination are clipped, not wrapped.
        /// </remarks>
        public static void Over(RawImage destination, RawImage source, int x, int y)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            // Clip to the destination so an oversized or off-canvas badge can't corrupt memory.
            var startX = Math.Max(0, -x);
            var startY = Math.Max(0, -y);
            var endX = Math.Min(source.Width, destination.Width - x);
            var endY = Math.Min(source.Height, destination.Height - y);

            for (var sy = startY; sy < endY; sy++)
            {
                var srcRow = sy * source.Stride;
                var dstRow = (y + sy) * destination.Stride;

                for (var sx = startX; sx < endX; sx++)
                {
                    var s = srcRow + sx * RawImage.BytesPerPixel;
                    var srcAlpha = source.Pixels[s + 3];

                    if (srcAlpha == 0)
                    {
                        continue;
                    }

                    var d = dstRow + (x + sx) * RawImage.BytesPerPixel;

                    if (srcAlpha == 255)
                    {
                        // Fully opaque: straight copy, no arithmetic needed.
                        destination.Pixels[d] = source.Pixels[s];
                        destination.Pixels[d + 1] = source.Pixels[s + 1];
                        destination.Pixels[d + 2] = source.Pixels[s + 2];
                        destination.Pixels[d + 3] = 255;
                        continue;
                    }

                    Blend(destination.Pixels, d, source.Pixels, s, srcAlpha);
                }
            }
        }

        /// <summary>
        /// out.a = sa + da*(1-sa);  out.c = (sc*sa + dc*da*(1-sa)) / out.a
        /// </summary>
        /// <remarks>
        /// Scaled to 0..255*255 so it stays in integer arithmetic. The common case here is an
        /// opaque JPEG cover underneath, where out.a is 255 and this reduces to a plain lerp —
        /// but the general form costs little and keeps the function honest for any input.
        /// </remarks>
        private static void Blend(byte[] dst, int d, byte[] src, int s, byte srcAlpha)
        {
            int dstAlpha = dst[d + 3];
            var inverse = 255 - srcAlpha;

            // 0..65025
            var outAlpha = srcAlpha * 255 + dstAlpha * inverse;
            if (outAlpha == 0)
            {
                dst[d] = 0;
                dst[d + 1] = 0;
                dst[d + 2] = 0;
                dst[d + 3] = 0;
                return;
            }

            for (var channel = 0; channel < 3; channel++)
            {
                var weighted = src[s + channel] * srcAlpha * 255 + dst[d + channel] * dstAlpha * inverse;
                dst[d + channel] = (byte)((weighted + outAlpha / 2) / outAlpha);
            }

            dst[d + 3] = (byte)((outAlpha + 127) / 255);
        }
    }
}
