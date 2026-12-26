using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Translumo.Utils
{
    internal static class BitmapSourceExtensions
    {
        private const int BMP_FILE_HEADER_SIZE = 14;

        /// <summary>
        /// Copies the image as PNG and DIB. Clipboard.SetImage uses formats that some apps can't read
        /// </summary>
        /// <param name="image">Frozen image</param>
        public static async Task CopyToClipboardAsync(this BitmapSource image)
        {
            // Apps treat the alpha channel of a DIB differently, so it is dropped. DIB is BMP without the file header
            var (png, dib) = await Task.Run(() =>
            {
                var opaqueImage = new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0);

                return (Encode(new PngBitmapEncoder(), opaqueImage), Encode(new BmpBitmapEncoder(), opaqueImage)[BMP_FILE_HEADER_SIZE..]);
            });

            var data = new DataObject();
            data.SetData("PNG", new MemoryStream(png), false);
            data.SetData(DataFormats.Dib, new MemoryStream(dib), false);
            Clipboard.SetDataObject(data, true);
        }

        public static void SaveAsPng(this BitmapSource image, string path)
        {
            File.WriteAllBytes(path, Encode(new PngBitmapEncoder(), new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0)));
        }

        /// <summary>
        /// Replaces every pixel with the average of the square around it
        /// </summary>
        public static BitmapSource Blur(this BitmapSource image, int radius)
        {
            const int CHANNELS = 4;

            int width = image.PixelWidth, height = image.PixelHeight, stride = width * CHANNELS;
            var pixels = new byte[stride * height];
            new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, stride, 0);

            // Averages of rows and then of columns give the same result as averages of squares
            var rows = new byte[pixels.Length];
            Parallel.For(0, height, y => AverageLine(pixels, rows, y * stride, CHANNELS, width, radius));
            var result = new byte[pixels.Length];
            Parallel.For(0, width, x => AverageLine(rows, result, x * CHANNELS, stride, height, radius));

            var blurred = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, result, stride);
            blurred.Freeze();

            return blurred;
        }

        private static void AverageLine(byte[] source, byte[] target, int start, int step, int count, int radius)
        {
            const int COLORS = 3;

            var size = 2 * radius + 1;
            for (var offset = start; offset < start + COLORS; offset++)
            {
                // Pixels outside of the image are the same as the nearest ones inside
                int GetPixel(int index) => source[offset + Math.Clamp(index, 0, count - 1) * step];

                var sum = 0;
                for (var i = -radius; i <= radius; i++)
                {
                    sum += GetPixel(i);
                }

                for (var i = 0; i < count; i++)
                {
                    target[offset + i * step] = (byte)((sum + radius) / size);
                    sum += GetPixel(i + radius + 1) - GetPixel(i - radius);
                }
            }
        }

        private static byte[] Encode(BitmapEncoder encoder, BitmapSource image)
        {
            using var stream = new MemoryStream();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(stream);

            return stream.ToArray();
        }
    }
}
