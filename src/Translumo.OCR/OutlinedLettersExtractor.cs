using System;
using System.Collections.Generic;
using System.Linq;
using OpenCvSharp;

namespace Translumo.OCR
{
    /// <summary>
    /// Finds letters separated by an outline of the opposite color from a detailed background (e.g. comics or game subtitles)
    /// and redraws only them
    /// </summary>
    internal static class OutlinedLettersExtractor
    {
        private const int MAX_LETTER_BRIGHTNESS = 110;
        private const int MIN_OUTLINE_BRIGHTNESS = 200;
        // Distances from the letter between which its outline is checked, closer pixels are blurred
        private const int OUTLINE_START = 2;
        private const int OUTLINE_END = 5;
        // Neighbour letters and defects can be there too
        private const double MIN_LETTER_OUTLINE = 0.8;
        private const double MIN_PUNCTUATION_OUTLINE = 0.85;
        // The dot and the stem of "i" are too close to have whole outlines
        private const double MIN_SEPARATE_OUTLINE = 0.6;

        private const int MIN_LETTERS = 4;
        private const int MIN_LETTER_HEIGHT = 12;
        // Outlines of smaller letters contain too much of their neighbours
        private const double MIN_RELIABLE_HEIGHT = 30;
        // Enlarging a whole screen would take long
        private const int MAX_ENLARGED_AREA = 4_000_000;
        private const int MIN_PUNCTUATION_SIZE = 3;
        // More is noise that would take long to check
        private const int MAX_PARTS = 20000;
        // Without so many extra details the engines read the original well
        private const double MIN_BACKGROUND_TO_LETTERS = 0.3;

        private sealed record Part(int Label, Rect Bounds, int Area, double Outline);

        /// <param name="Image">Black letters on white or null if there is no such text</param>
        /// <param name="HasDetailedBackground">False for ordinary text, e.g. in a speech bubble</param>
        public sealed record Result(Mat Image, int Letters, double Height, bool HasDetailedBackground) : IDisposable
        {
            public static readonly Result Empty = new(null, 0, 0, false);

            public void Dispose() => Image?.Dispose();
        }

        /// <returns>Must be disposed</returns>
        public static Result Extract(Mat gray)
        {
            var result = ExtractAnyColor(gray);
            var scale = MIN_RELIABLE_HEIGHT / result.Height;
            if (result.Image == null || result.Height >= MIN_RELIABLE_HEIGHT || gray.Width * (double)gray.Height * scale * scale > MAX_ENLARGED_AREA)
            {
                return result;
            }

            using var enlarged = new Mat();
            Cv2.Resize(gray, enlarged, new Size(), scale, scale, InterpolationFlags.Cubic);
            var enlargedResult = ExtractAnyColor(enlarged);
            if (enlargedResult.Letters < result.Letters)
            {
                enlargedResult.Dispose();

                return result;
            }

            result.Dispose();

            return enlargedResult;
        }

        private static Result ExtractAnyColor(Mat gray)
        {
            using var inverted = new Mat();
            Cv2.BitwiseNot(gray, inverted);
            var dark = ExtractDark(gray);
            var light = ExtractDark(inverted);
            if (dark.Letters >= light.Letters)
            {
                light.Dispose();

                return dark;
            }

            dark.Dispose();

            return light;
        }

        private static Result ExtractDark(Mat gray)
        {
            using var binary = new Mat();
            using var labels = new Mat();
            using var stats = new Mat();
            using var centroids = new Mat();
            Cv2.Threshold(gray, binary, MAX_LETTER_BRIGHTNESS, 255, ThresholdTypes.BinaryInv);
            var count = Cv2.ConnectedComponentsWithStats(binary, labels, stats, centroids);

            var candidates = new List<Part>();
            for (var i = 1; i < count; i++)
            {
                var bounds = new Rect(stats.At<int>(i, 0), stats.At<int>(i, 1), stats.At<int>(i, 2), stats.At<int>(i, 3));
                var area = stats.At<int>(i, 4);
                if (bounds.Height >= MIN_PUNCTUATION_SIZE && area >= MIN_PUNCTUATION_SIZE * MIN_PUNCTUATION_SIZE)
                {
                    candidates.Add(new Part(i, bounds, area, 0));
                }
            }

            if (candidates.Count > MAX_PARTS)
            {
                return Result.Empty;
            }

            var parts = GetOutlined(gray, labels, candidates);
            var heights = parts.Where(part => part.Bounds.Height >= MIN_LETTER_HEIGHT).Select(part => part.Bounds.Height).Order().ToArray();
            if (heights.Length < MIN_LETTERS)
            {
                return Result.Empty;
            }

            double height = heights[heights.Length / 2];
            var letters = parts.Where(part => part.Bounds.Height >= height * 0.75 && part.Bounds.Height <= height * 1.9).ToArray();
            var punctuation = parts.Where(part => IsPunctuation(part, letters, height)).ToList();
            AddDotsInRow(punctuation, parts, height);
            var text = letters.Concat(punctuation).ToArray();
            var textArea = text.Sum(part => part.Area);
            if (letters.Length < MIN_LETTERS)
            {
                return Result.Empty;
            }

            var result = new Mat(gray.Size(), MatType.CV_8UC1, Scalar.White);
            foreach (var part in text)
            {
                using var mask = labels[part.Bounds].Equals(part.Label).ToMat();
                gray[part.Bounds].CopyTo(result[part.Bounds], mask);
            }

            return new Result(result, letters.Length, height, Cv2.CountNonZero(binary) - textArea >= textArea * MIN_BACKGROUND_TO_LETTERS);
        }

        private static Part[] GetOutlined(Mat gray, Mat labels, List<Part> candidates)
        {
            using var start = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(OUTLINE_START * 2 + 1, OUTLINE_START * 2 + 1));
            using var end = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(OUTLINE_END * 2 + 1, OUTLINE_END * 2 + 1));
            using var light = new Mat();
            Cv2.Threshold(gray, light, MIN_OUTLINE_BRIGHTNESS, 255, ThresholdTypes.Binary);

            double GetOutlineRatio(Part part, Mat ignored)
            {
                var area = part.Bounds;
                area.Inflate(OUTLINE_END + 1, OUTLINE_END + 1);
                area = area.Intersect(new Rect(0, 0, gray.Width, gray.Height));

                using var mask = labels[area].Equals(part.Label).ToMat();
                using var outline = new Mat();
                using var inner = new Mat();
                Cv2.Dilate(mask, outline, end);
                Cv2.Dilate(mask, inner, start);
                Cv2.Subtract(outline, inner, outline);
                if (ignored != null)
                {
                    Cv2.Subtract(outline, ignored[area], outline);
                }

                var outlineArea = Cv2.CountNonZero(outline);
                if (outlineArea == 0)
                {
                    return 0;
                }

                Cv2.BitwiseAnd(outline, light[area], outline);

                return Cv2.CountNonZero(outline) / (double)outlineArea;
            }

            var parts = candidates
                .Select(part => part with { Outline = GetOutlineRatio(part, null) })
                .Where(part => part.Outline >= MIN_SEPARATE_OUTLINE)
                .ToArray();

            // Stems are narrow, unlike most of the details of the background
            bool IsStem(Part part) => part.Outline < MIN_PUNCTUATION_OUTLINE && part.Bounds.Width * 2 <= part.Bounds.Height;
            bool IsDotOf(Part dot, Part stem) => dot.Bounds.Height * 2 <= stem.Bounds.Height
                && dot.Bounds.Bottom <= stem.Bounds.Top + 1 && stem.Bounds.Top - dot.Bounds.Bottom <= OUTLINE_END * 2
                && dot.Bounds.Left < stem.Bounds.Right + OUTLINE_START && dot.Bounds.Right > stem.Bounds.Left - OUTLINE_START;

            using var pairs = new Mat(gray.Size(), MatType.CV_8UC1, Scalar.Black);
            var paired = new HashSet<int>();
            foreach (var stem in parts.Where(IsStem))
            {
                foreach (var pair in parts.Where(dot => IsDotOf(dot, stem)).Append(stem))
                {
                    if (paired.Add(pair.Label))
                    {
                        using var mask = labels[pair.Bounds].Equals(pair.Label).ToMat();
                        pairs[pair.Bounds].SetTo(Scalar.White, mask);
                    }
                }
            }

            return parts
                .Select(part => paired.Contains(part.Label) ? part with { Outline = GetOutlineRatio(part, pairs) } : part)
                .Where(part => part.Outline >= MIN_LETTER_OUTLINE)
                .ToArray();
        }

        /// <summary>
        /// Only one dot of an ellipsis is close to a letter
        /// </summary>
        private static void AddDotsInRow(List<Part> punctuation, Part[] parts, double height)
        {
            bool IsDot(Part part) => part.Outline >= MIN_PUNCTUATION_OUTLINE && part.Area >= height * height * 0.015
                && part.Bounds.Width <= height * 0.4 && part.Bounds.Height <= height * 0.4;
            bool IsNextTo(Part first, Part second) => Math.Abs(first.Bounds.Bottom - second.Bounds.Bottom) <= height * 0.1
                && Math.Max(first.Bounds.Left - second.Bounds.Right, second.Bounds.Left - first.Bounds.Right) <= height * 0.4
                && Math.Max(first.Area, second.Area) <= Math.Min(first.Area, second.Area) * 1.7;

            var dots = new Queue<Part>(punctuation.Where(IsDot));
            var others = parts.Where(IsDot).Except(punctuation).ToList();
            while (dots.TryDequeue(out var dot))
            {
                foreach (var next in others.Where(other => IsNextTo(dot, other)).ToArray())
                {
                    others.Remove(next);
                    punctuation.Add(next);
                    dots.Enqueue(next);
                }
            }
        }

        private static bool IsPunctuation(Part part, Part[] letters, double height)
        {
            var bounds = part.Bounds;
            var isMark = bounds.Width <= height * 0.5;
            var isDash = bounds.Height <= height * 0.2 && bounds.Width <= height;
            if (bounds.Height >= height * 0.75 || !(isMark || isDash) || part.Area < height * height * 0.015 || part.Outline < MIN_PUNCTUATION_OUTLINE)
            {
                return false;
            }

            var isNearLetter = false;
            foreach (var letter in letters.Select(letter => letter.Bounds))
            {
                // Defects inside letters like O
                if (bounds.Left >= letter.Left && bounds.Right <= letter.Right
                    && bounds.Top >= letter.Top + height * 0.1 && bounds.Bottom <= letter.Bottom - height * 0.1)
                {
                    return false;
                }

                isNearLetter |= bounds.Left < letter.Right + height * 0.4 && bounds.Right > letter.Left - height * 0.4
                                && bounds.Top < letter.Bottom + height * 0.05 && bounds.Bottom > letter.Top + height * 0.1;
            }

            return isNearLetter;
        }
    }
}
