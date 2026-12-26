using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OpenCvSharp;

namespace Translumo.OCR.EasyOCR
{
    /// <summary>
    /// Merges several readings of the same text in capitals
    /// </summary>
    internal static class CapitalReadingMerger
    {
        // Reading takes longer for bigger images
        private const int MAX_THIN_IMAGE_AREA = 3_000_000;
        private const int THIN_IMAGE_SCALE = 2;
        private const double MAX_WORD_DIFFERENCE = 0.6;
        private const double SKIPPED_WORD_COST = 0.5;

        // Digits followed by letters are misread letters, except for ordinals
        private static readonly Regex NumberRegex = new(@"^(\p{L}*\d+|\d+(ST|ND|RD|TH|S))$", RegexOptions.Compiled);

        private static readonly Regex RepeatedCommaRegex = new(",{2,}", RegexOptions.Compiled);

        private sealed record Word(string Prefix, string Letters, string Suffix, bool IsConfirmed = false)
        {
            public override string ToString() => Prefix + Letters + Suffix;
        }

        public static bool HasNumbers(string[] lines) => GetWords(lines).Any(word => NumberRegex.IsMatch(word.Letters));

        /// <param name="image">Black text on white</param>
        /// <returns>The same text with two thicknesses of strokes, empty if the image is too big</returns>
        public static byte[][] CreateThinImages(byte[] image)
        {
            using var gray = Cv2.ImDecode(image, ImreadModes.Grayscale);
            if (gray.Width * (double)gray.Height * THIN_IMAGE_SCALE * THIN_IMAGE_SCALE > MAX_THIN_IMAGE_AREA)
            {
                return Array.Empty<byte[]>();
            }

            using var enlarged = new Mat();
            Cv2.Resize(gray, enlarged, new Size(), THIN_IMAGE_SCALE, THIN_IMAGE_SCALE, InterpolationFlags.Cubic);

            return new[] { MorphShapes.Cross, MorphShapes.Rect }.Select(shape =>
            {
                using var kernel = Cv2.GetStructuringElement(shape, new Size(3, 3));
                using var thin = new Mat();
                Cv2.Dilate(enlarged, thin, kernel);

                return thin.ToBytes(".png");
            }).ToArray();
        }

        /// <param name="lines">Reading with all punctuation</param>
        /// <param name="letterReadings">More accurate readings of letters without digits and dots</param>
        public static string[] Merge(string[] lines, string[][] letterReadings)
        {
            var words = GetWords(letterReadings[0]);
            foreach (var reading in letterReadings.Skip(1))
            {
                // Letters are skipped more often than added
                words = MergeWords(words, GetWords(reading), (word, other) => word with
                {
                    Letters = other.Letters.Length > word.Letters.Length ? other.Letters : word.Letters,
                    IsConfirmed = true
                });
            }

            words = MergeWords(words, GetWords(lines), (word, other) => word with
            {
                Prefix = SelectPunctuation(word.Prefix, other.Prefix),
                Suffix = SelectPunctuation(word.Suffix, other.Suffix),
                IsConfirmed = true
            });

            // Separate punctuation can be taken for a letter
            words = words.Where(word => word.IsConfirmed || word.Letters.Length != 1).ToArray();

            return words.Length == 0 ? lines : new[] { string.Join(' ', words.Select(word => word.ToString())) };
        }

        private static string SelectPunctuation(string withoutDots, string withDots)
        {
            var isMissed = withoutDots.Length == 0 && withDots.IndexOfAny(new[] { ',', ';', ':', '!', '?' }) >= 0;
            var punctuation = isMissed || withDots.Contains('.') ? withDots : withoutDots;

            return RepeatedCommaRegex.Replace(punctuation, ",");
        }

        private static Word[] GetWords(string[] lines)
        {
            return lines
                .SelectMany(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Select(text =>
                {
                    var start = text.TakeWhile(character => !char.IsLetterOrDigit(character)).Count();
                    var end = text.Length - text.Reverse().TakeWhile(character => !char.IsLetterOrDigit(character)).Count();

                    return start >= end ? new Word(text, string.Empty, string.Empty) : new Word(text[..start], text[start..end], text[end..]);
                })
                .ToArray();
        }

        /// <summary>
        /// Finds the same words in both texts (as in Levenshtein distance, but for words) and merges them
        /// </summary>
        private static Word[] MergeWords(Word[] words, Word[] others, Func<Word, Word, Word> merge)
        {
            var costs = new double[words.Length + 1, others.Length + 1];
            var differences = new double[words.Length, others.Length];
            for (var i = 0; i <= words.Length; i++)
            {
                for (var j = 0; j <= others.Length; j++)
                {
                    if (i == 0 || j == 0)
                    {
                        costs[i, j] = (i + j) * SKIPPED_WORD_COST;
                        continue;
                    }

                    differences[i - 1, j - 1] = GetDifference(words[i - 1].Letters, others[j - 1].Letters);
                    costs[i, j] = Math.Min(costs[i - 1, j - 1] + differences[i - 1, j - 1], Math.Min(costs[i - 1, j], costs[i, j - 1]) + SKIPPED_WORD_COST);
                }
            }

            var result = words.ToArray();
            for (int i = words.Length, j = others.Length; i > 0 && j > 0;)
            {
                if (costs[i, j] == costs[i - 1, j - 1] + differences[i - 1, j - 1])
                {
                    i--;
                    j--;
                    if (differences[i, j] <= MAX_WORD_DIFFERENCE)
                    {
                        result[i] = merge(words[i], others[j]);
                    }
                }
                else if (costs[i, j] == costs[i - 1, j] + SKIPPED_WORD_COST)
                {
                    i--;
                }
                else
                {
                    j--;
                }
            }

            return result;
        }

        /// <returns>From 0 for the same words to 1 for completely different</returns>
        private static double GetDifference(string first, string second)
        {
            var previous = Enumerable.Range(0, second.Length + 1).ToArray();
            var current = new int[second.Length + 1];
            for (var i = 0; i < first.Length; i++)
            {
                current[0] = i + 1;
                for (var j = 0; j < second.Length; j++)
                {
                    current[j + 1] = Math.Min(previous[j] + (first[i] == second[j] ? 0 : 1), Math.Min(previous[j + 1], current[j]) + 1);
                }

                (previous, current) = (current, previous);
            }

            return previous[second.Length] / (double)Math.Max(1, Math.Max(first.Length, second.Length));
        }
    }
}
