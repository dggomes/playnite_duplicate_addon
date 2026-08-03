using System;
using LibraryEntryDuplicator.Services;
using Xunit;

namespace LibraryEntryDuplicator.Tests
{
    public class AlphaCompositorTests
    {
        private static RawImage Solid(int w, int h, byte b, byte g, byte r, byte a)
        {
            var image = RawImage.Empty(w, h);
            for (var i = 0; i < w * h; i++)
            {
                image.Pixels[i * 4] = b;
                image.Pixels[i * 4 + 1] = g;
                image.Pixels[i * 4 + 2] = r;
                image.Pixels[i * 4 + 3] = a;
            }

            return image;
        }

        private static (byte B, byte G, byte R, byte A) PixelAt(RawImage image, int x, int y)
        {
            var o = image.OffsetOf(x, y);
            return (image.Pixels[o], image.Pixels[o + 1], image.Pixels[o + 2], image.Pixels[o + 3]);
        }

        [Fact]
        public void OpaqueSourceReplacesDestination()
        {
            var dst = Solid(4, 4, 10, 20, 30, 255);
            var src = Solid(2, 2, 200, 210, 220, 255);

            AlphaCompositor.Over(dst, src, 1, 1);

            Assert.Equal((200, 210, 220, 255), PixelAt(dst, 1, 1));
            Assert.Equal((200, 210, 220, 255), PixelAt(dst, 2, 2));
        }

        [Fact]
        public void FullyTransparentSourceLeavesDestinationUntouched()
        {
            var dst = Solid(4, 4, 10, 20, 30, 255);
            var src = Solid(4, 4, 200, 210, 220, 0);

            AlphaCompositor.Over(dst, src, 0, 0);

            Assert.Equal((10, 20, 30, 255), PixelAt(dst, 2, 2));
        }

        [Fact]
        public void HalfAlphaOverOpaqueIsAMidpointBlend()
        {
            // The dominant real case: a semi-transparent badge edge over an opaque JPEG cover.
            // out = src*a + dst*(1-a) => 200*128/255 + 0*(127/255) ~= 100
            var dst = Solid(2, 2, 0, 0, 0, 255);
            var src = Solid(2, 2, 200, 200, 200, 128);

            AlphaCompositor.Over(dst, src, 0, 0);

            var (b, g, r, a) = PixelAt(dst, 0, 0);
            Assert.Equal(255, a);
            Assert.InRange(b, 99, 101);
            Assert.InRange(g, 99, 101);
            Assert.InRange(r, 99, 101);
        }

        [Fact]
        public void CompositingOverOpaqueKeepsResultOpaque()
        {
            var dst = Solid(3, 3, 50, 60, 70, 255);
            var src = Solid(3, 3, 200, 200, 200, 77);

            AlphaCompositor.Over(dst, src, 0, 0);

            for (var y = 0; y < 3; y++)
            {
                for (var x = 0; x < 3; x++)
                {
                    Assert.Equal(255, PixelAt(dst, x, y).A);
                }
            }
        }

        [Fact]
        public void TransparentOverTransparentStaysTransparent()
        {
            var dst = RawImage.Empty(2, 2);
            var src = Solid(2, 2, 90, 90, 90, 0);

            AlphaCompositor.Over(dst, src, 0, 0);

            Assert.Equal((0, 0, 0, 0), PixelAt(dst, 0, 0));
        }

        [Fact]
        public void SemiOverSemiAccumulatesAlpha()
        {
            var dst = Solid(1, 1, 0, 0, 0, 128);
            var src = Solid(1, 1, 255, 255, 255, 128);

            AlphaCompositor.Over(dst, src, 0, 0);

            // 0.5 + 0.5*0.5 = 0.75 -> ~191
            Assert.InRange(PixelAt(dst, 0, 0).A, 190, 192);
        }

        [Fact]
        public void PlacesTheSourceAtTheGivenOffsetOnly()
        {
            var dst = Solid(6, 6, 0, 0, 0, 255);
            var src = Solid(2, 2, 255, 255, 255, 255);

            AlphaCompositor.Over(dst, src, 3, 4);

            Assert.Equal((0, 0, 0, 255), PixelAt(dst, 2, 4));
            Assert.Equal((255, 255, 255, 255), PixelAt(dst, 3, 4));
            Assert.Equal((255, 255, 255, 255), PixelAt(dst, 4, 5));
            Assert.Equal((0, 0, 0, 255), PixelAt(dst, 5, 5));
        }

        [Theory]
        [InlineData(-1, -1)]
        [InlineData(3, 3)]
        [InlineData(-5, 2)]
        [InlineData(0, 7)]
        public void ClipsRatherThanWrappingOrThrowing(int x, int y)
        {
            var dst = Solid(4, 4, 0, 0, 0, 255);
            var src = Solid(2, 2, 255, 255, 255, 255);

            var exception = Record.Exception(() => AlphaCompositor.Over(dst, src, x, y));

            Assert.Null(exception);
        }

        [Fact]
        public void ClippedSourceStillDrawsItsVisiblePart()
        {
            var dst = Solid(4, 4, 0, 0, 0, 255);
            var src = Solid(2, 2, 255, 255, 255, 255);

            AlphaCompositor.Over(dst, src, -1, -1);

            // Only the source's bottom-right pixel lands on the canvas, at (0,0).
            Assert.Equal((255, 255, 255, 255), PixelAt(dst, 0, 0));
            Assert.Equal((0, 0, 0, 255), PixelAt(dst, 1, 0));
            Assert.Equal((0, 0, 0, 255), PixelAt(dst, 0, 1));
        }

        [Fact]
        public void RejectsNullArguments()
        {
            var image = RawImage.Empty(1, 1);

            Assert.Throws<ArgumentNullException>(() => AlphaCompositor.Over(null, image, 0, 0));
            Assert.Throws<ArgumentNullException>(() => AlphaCompositor.Over(image, null, 0, 0));
        }

        [Fact]
        public void RawImageRejectsAMismatchedBuffer()
        {
            Assert.Throws<ArgumentException>(() => new RawImage(2, 2, new byte[15]));
        }
    }
}
