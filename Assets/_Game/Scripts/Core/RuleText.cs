using System.Collections.Generic;
using System.Linq;

namespace Jobsite.Core
{
    // "Pick the requirement it breaks" draws its wrong answers from other conditions on site. Two citations can carry the same
    // rule in different words (an open hole and a marked cover), and then the wrong answer is right as well.
    public static class RuleText
    {
        public static bool SaysTheSame(string a, string b)
        {
            var x = Words(a); var y = Words(b);
            if (x.Count == 0 || y.Count == 0) return false;
            return x.Count(y.Contains) * 2 >= System.Math.Min(x.Count, y.Count);
        }

        private static HashSet<string> Words(string s) => new HashSet<string>(
            new string((s ?? "").ToLowerInvariant().Select(ch => char.IsLetter(ch) ? ch : ' ').ToArray()).Split(' ')
                .Where(w => w.Length > 3).Select(w => w.TrimEnd('s')));
    }
}
