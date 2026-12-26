using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Translumo.Processing.TextProcessing
{
    /// <summary>
    /// Fixes capitals of handwritten fonts that were taken for digits, e.g. "4P" instead of "UP"
    /// </summary>
    public static class CapitalTextCorrector
    {
        private const int MIN_VOTES = 2;

        private static readonly Regex WordRegex = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);

        /// <param name="readings">All results for the same text, including the corrected one</param>
        public static string ReplaceMisreadDigits(string text, IReadOnlyCollection<string> readings)
        {
            var words = GetWords(text);
            var readingWords = readings.Select(GetWords).ToArray();
            var index = -1;

            return WordRegex.Replace(text, match =>
            {
                index++;
                if (!match.Value.Any(char.IsDigit))
                {
                    return match.Value;
                }

                var variants = readingWords
                    .Select(others => FindSameWord(words, index, others))
                    .Where(word => word != null)
                    .GroupBy(word => word)
                    .ToDictionary(group => group.Key, group => group.Count());
                var best = variants.Where(variant => variant.Key.All(char.IsLetter)).OrderByDescending(variant => variant.Value).FirstOrDefault();

                return best.Value >= MIN_VOTES && best.Value > variants.GetValueOrDefault(words[index]) ? best.Key : match.Value;
            });
        }

        private static string[] GetWords(string text)
        {
            return WordRegex.Matches(text).Select(match => match.Value.ToUpperInvariant()).ToArray();
        }

        /// <summary>
        /// The same word has the same letters, only digits can differ, and at least one same neighbour
        /// </summary>
        private static string FindSameWord(string[] words, int index, string[] others)
        {
            var word = words[index];
            for (var i = 0; i < others.Length; i++)
            {
                var isSameWord = others[i].Length == word.Length && word.Zip(others[i]).All(pair => char.IsDigit(pair.First) || pair.First == pair.Second);
                if (isSameWord && (IsSameNeighbour(words, index - 1, others, i - 1) || IsSameNeighbour(words, index + 1, others, i + 1)))
                {
                    return others[i];
                }
            }

            return null;
        }

        private static bool IsSameNeighbour(string[] words, int index, string[] others, int otherIndex)
        {
            return index >= 0 && index < words.Length && otherIndex >= 0 && otherIndex < others.Length && words[index] == others[otherIndex];
        }
    }
}
