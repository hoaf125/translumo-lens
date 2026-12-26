using System.Drawing;
using System.IO;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace Translumo.OCR
{
    public static class ImageHelper
    {
        public static Mat ToGrayScale(byte[] image)
        {
            using var stream = new MemoryStream(image);
            using var bitmap = new Bitmap(stream);
            var src = bitmap.ToMat();
            Cv2.CvtColor(src, src, ColorConversionCodes.BGR2GRAY);
            Cv2.Threshold(src, src, 150, 255, ThresholdTypes.Binary);

            return src;
        }

        public static byte[] UnionImages(Mat image, Mat image2)
        {
            using (var res = new Mat(image.Size(), image.Type()))
            {
                Cv2.BitwiseAnd(image, image2, res);

                return res.ToBytes(".tif");
            }
        }
    }
}
