using System;
using System.Collections.Generic;
using System.Linq;
using OpenCvSharp;

namespace Translumo.OCR
{
    /// <summary>
    /// Finds letters which differ from the background only by their outline (e.g. black letters with a white outline on black)
    /// and redraws them as plain black text on white. OCR engines see mostly the outline of such text
    /// </summary>
    public static class OutlinedTextCleaner
    {
        private const int BINARY_THRESHOLD = 128;
        private const int MIN_LETTER_HEIGHT = 8;
        private const int MIN_LETTERS = 3;
        // There are fewer of them even on a screen full of text, more is noise that would take long to check
        private const int MAX_CONTOURS = 20000;
        // Letters have few holes, the background inside a frame has a lot of them
        private const int MAX_LETTER_HOLES = 4;
        private const double MIN_FRAME_SIZE = 0.25;
        // Letters consist of strokes, unlike holes in ordinary letters
        private const double MAX_STROKE_THICKNESS = 0.4;
        // Ordinary text is below 0.2, outlined is above 0.45
        private const double MIN_LETTERS_TO_OUTLINE = 0.35;

        /// <returns>Null if there is no such text</returns>
        public static CleanedText TryClean(byte[] image)
        {
            using var gray = Cv2.ImDecode(image, ImreadModes.Grayscale);
            // The extractor removes the background better, but needs thicker outlines
            using var letters = OutlinedLettersExtractor.Extract(gray);
            if (letters.HasDetailedBackground)
            {
                return TextStraightener.Straighten(letters.Image);
            }

            using var text = TryCleanNested(gray);
            if (text != null)
            {
                return TextStraightener.Straighten(text);
            }

            // Engines read ordinary text well, except for capitals of handwritten fonts, which are taken for small letters
            var ordinaryText = letters.Image == null ? null : TextStraightener.Straighten(letters.Image);

            return ordinaryText?.IsOnlyCapitals == true ? ordinaryText : null;
        }

        private static Mat TryCleanNested(Mat gray)
        {
            using var binary = new Mat();
            // Border makes sure that the background is a single area around the text
            Cv2.CopyMakeBorder(gray, binary, 2, 2, 2, 2, BorderTypes.Replicate);
            Cv2.Threshold(binary, binary, BINARY_THRESHOLD, 255, ThresholdTypes.Binary);
            if (IsLightBackground(binary))
            {
                Cv2.BitwiseNot(binary, binary);
            }

            Cv2.Rectangle(binary, new Rect(0, 0, binary.Width, binary.Height), Scalar.Black, 2);

            // Nesting levels: 0 - outline, 1 - letter, 2 - outline of a hole in the letter, 3 - background in this hole
            Cv2.FindContours(binary, out Point[][] contours, out HierarchyIndex[] hierarchy, RetrievalModes.Tree, ContourApproximationModes.ApproxNone);
            if (contours.Length is 0 or > MAX_CONTOURS)
            {
                return null;
            }

            var areasToDraw = new List<(int area, int[] holes)>();
            double lettersArea = 0, outlineArea = 0;
            var letters = 0;
            var outlines = new Queue<int>(GetSiblings(hierarchy, 0));
            while (outlines.TryDequeue(out var outline))
            {
                var areas = GetSiblings(hierarchy, hierarchy[outline].Child).ToArray();
                if (areas.Length > 0)
                {
                    outlineArea += Cv2.ContourArea(contours[outline]);
                }

                foreach (var area in areas)
                {
                    var holes = GetSiblings(hierarchy, hierarchy[area].Child).ToArray();
                    outlineArea -= Cv2.ContourArea(contours[area]);
                    if (holes.Length > MAX_LETTER_HOLES && IsFrame(contours[area], binary))
                    {
                        // Text can be inside the frame
                        foreach (var hole in holes)
                        {
                            outlines.Enqueue(hole);
                        }

                        continue;
                    }

                    if (IsLetter(contours, area, holes))
                    {
                        letters++;
                        lettersArea += Cv2.ContourArea(contours[area]) - holes.Sum(hole => Cv2.ContourArea(contours[hole]));
                    }

                    // Other areas can be punctuation or joined letters
                    areasToDraw.Add((area, holes));
                }
            }

            if (letters < MIN_LETTERS || lettersArea < outlineArea * MIN_LETTERS_TO_OUTLINE)
            {
                return null;
            }

            var result = new Mat(binary.Size(), MatType.CV_8UC1, Scalar.White);
            foreach (var (area, holes) in areasToDraw)
            {
                FillArea(result, contours, area, holes, Scalar.Black, Scalar.White);
            }

            return result;
        }

        private static bool IsFrame(Point[] contour, Mat image)
        {
            var bounds = Cv2.BoundingRect(contour);

            return bounds.Width * (double)bounds.Height >= image.Width * (double)image.Height * MIN_FRAME_SIZE;
        }

        private static bool IsLightBackground(Mat binary)
        {
            using var top = binary.Row(0);
            using var bottom = binary.Row(binary.Rows - 1);
            using var left = binary.Col(0);
            using var right = binary.Col(binary.Cols - 1);
            var light = Cv2.CountNonZero(top) + Cv2.CountNonZero(bottom) + Cv2.CountNonZero(left) + Cv2.CountNonZero(right);

            return light > binary.Rows + binary.Cols;
        }

        private static bool IsLetter(Point[][] contours, int area, int[] holes)
        {
            var bounds = Cv2.BoundingRect(contours[area]);
            if (bounds.Height < MIN_LETTER_HEIGHT || holes.Length > MAX_LETTER_HOLES)
            {
                return false;
            }

            using var mask = new Mat(bounds.Height + 2, bounds.Width + 2, MatType.CV_8UC1, Scalar.Black);
            var offset = new Point(1 - bounds.X, 1 - bounds.Y);
            FillArea(mask, contours, area, holes, Scalar.White, Scalar.Black, offset);

            using var distances = new Mat();
            Cv2.DistanceTransform(mask, distances, DistanceTypes.L2, DistanceTransformMasks.Mask3);
            Cv2.MinMaxLoc(distances, out _, out double radius);

            return radius * 2 <= Math.Max(bounds.Width, bounds.Height) * MAX_STROKE_THICKNESS;
        }

        private static void FillArea(Mat image, Point[][] contours, int area, int[] holes, Scalar color, Scalar holeColor, Point? offset = null)
        {
            // Only the needed contours are passed, because all of them are copied on each call
            Cv2.DrawContours(image, new[] { contours[area] }, 0, color, -1, offset: offset);
            if (holes.Length > 0)
            {
                Cv2.DrawContours(image, holes.Select(hole => contours[hole]), -1, holeColor, -1, offset: offset);
            }
        }

        private static IEnumerable<int> GetSiblings(HierarchyIndex[] hierarchy, int first)
        {
            for (var index = first; index >= 0; index = hierarchy[index].Next)
            {
                yield return index;
            }
        }
    }
}
