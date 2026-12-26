using System;
using System.Linq;
using OpenCvSharp;

namespace Translumo.OCR
{
    /// <summary>
    /// Prepares cleaned text for recognition: engines often misread slanted handwritten fonts
    /// </summary>
    internal static class TextStraightener
    {
        private const double MAX_SLANT = 0.5;
        private const double SLANT_STEP = 0.05;
        private const double MIN_SLANT = 0.15;
        // Slightly slanted letters are read better than completely straightened ones
        private const double CORRECTION_RATIO = 0.55;
        private const int MARGIN = 20;
        private const double SMALLER_IMAGE_SCALE = 0.7;
        private const int MIN_LETTER_HEIGHT = 12;
        private const double CAPITALS_HEIGHT_TOLERANCE = 0.15;
        private const double MIN_CAPITALS_RATIO = 0.9;

        /// <param name="text">Black text on white</param>
        public static CleanedText Straighten(Mat text)
        {
            using var image = new Mat();
            // Empty space around the text affects recognition, so the result would depend on how the region is selected
            using var textOnly = text[GetTextBounds(text)];
            Cv2.CopyMakeBorder(textOnly, image, MARGIN, MARGIN, MARGIN, MARGIN, BorderTypes.Constant | BorderTypes.Isolated, Scalar.White);
            var isOnlyCapitals = IsOnlyCapitals(image);

            var slant = GetSlant(image);
            if (Math.Abs(slant) < MIN_SLANT)
            {
                return CreateResult(image, isOnlyCapitals);
            }

            using var straight = Shear(image, slant * CORRECTION_RATIO, InterpolationFlags.Cubic);
            Cv2.GaussianBlur(straight, straight, new Size(3, 3), 0);

            return CreateResult(straight, isOnlyCapitals);
        }

        private static CleanedText CreateResult(Mat image, bool isOnlyCapitals)
        {
            using var smaller = new Mat();
            Cv2.Resize(image, smaller, new Size(), SMALLER_IMAGE_SCALE, SMALLER_IMAGE_SCALE, InterpolationFlags.Area);

            return new CleanedText(image.ToBytes(".png"), smaller.ToBytes(".png"), isOnlyCapitals);
        }

        private static Rect GetTextBounds(Mat image)
        {
            using var binary = new Mat();
            using var points = new Mat();
            Cv2.Threshold(image, binary, 128, 255, ThresholdTypes.BinaryInv);
            Cv2.FindNonZero(binary, points);

            return points.Empty() ? new Rect(0, 0, image.Width, image.Height) : Cv2.BoundingRect(points);
        }

        /// <summary>
        /// Vertical strokes make columns differ the most when the letters are straight
        /// </summary>
        private static double GetSlant(Mat image)
        {
            double bestSlant = 0, bestContrast = 0;
            var steps = (int)Math.Round(MAX_SLANT / SLANT_STEP);
            foreach (var step in Enumerable.Range(-steps, steps * 2 + 1))
            {
                var slant = step * SLANT_STEP;
                using var sheared = Shear(image, slant, InterpolationFlags.Linear);
                using var columns = new Mat();
                Cv2.Reduce(sheared, columns, ReduceDimension.Row, ReduceTypes.Sum, MatType.CV_32F);
                using var difference = new Mat();
                Cv2.Subtract(columns.ColRange(1, columns.Cols), columns.ColRange(0, columns.Cols - 1), difference);
                var contrast = Cv2.Norm(difference);
                if (contrast > bestContrast)
                {
                    bestContrast = contrast;
                    bestSlant = slant;
                }
            }

            return bestSlant;
        }

        private static Mat Shear(Mat image, double slant, InterpolationFlags interpolation)
        {
            var extraWidth = (int)Math.Ceiling(Math.Abs(slant) * image.Height);
            using var matrix = new Mat(2, 3, MatType.CV_64FC1, Scalar.All(0));
            matrix.Set(0, 0, 1d);
            matrix.Set(0, 1, slant);
            matrix.Set(0, 2, slant < 0 ? (double)extraWidth : 0);
            matrix.Set(1, 1, 1d);
            var result = new Mat();
            Cv2.WarpAffine(image, result, matrix, new Size(image.Width + extraWidth, image.Height), interpolation, BorderTypes.Constant, Scalar.White);

            return result;
        }

        private static bool IsOnlyCapitals(Mat image)
        {
            using var binary = new Mat();
            using var labels = new Mat();
            using var stats = new Mat();
            using var centroids = new Mat();
            Cv2.Threshold(image, binary, 128, 255, ThresholdTypes.BinaryInv);
            var count = Cv2.ConnectedComponentsWithStats(binary, labels, stats, centroids);
            var heights = Enumerable.Range(1, count - 1).Select(i => stats.At<int>(i, 3)).Where(height => height >= MIN_LETTER_HEIGHT).Order().ToArray();
            if (heights.Length == 0)
            {
                return false;
            }

            // Punctuation is lower
            var letters = heights.Where(height => height > heights[heights.Length / 2] * 0.7).ToArray();
            var capitalHeight = letters[letters.Length / 2];

            return letters.Count(height => Math.Abs(height - capitalHeight) <= capitalHeight * CAPITALS_HEIGHT_TOLERANCE) >= letters.Length * MIN_CAPITALS_RATIO;
        }
    }
}
