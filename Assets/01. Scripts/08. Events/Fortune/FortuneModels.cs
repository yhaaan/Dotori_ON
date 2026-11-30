using System;
using System.Collections.Generic;
using System.Globalization;

namespace DOTORION.Events.Fortune
{
    /// <summary>The six fortunes a member can pick from each day, one of them; saved by name, so the numbers are free.</summary>
    public enum FortuneCategory { Love = 0, Money = 1, Work = 2, Study = 3, Health = 4, Total = 5 }

    public static class FortuneCategories
    {
        /// <summary>The choices, in Naver's tab order: the overall fortune first.</summary>
        public static readonly FortuneCategory[] All =
        {
            FortuneCategory.Total, FortuneCategory.Love, FortuneCategory.Money,
            FortuneCategory.Work, FortuneCategory.Study, FortuneCategory.Health,
        };

        /// <summary>The five Naver lists under the overall fortune, each in its own panel.</summary>
        public static readonly FortuneCategory[] Details =
            { FortuneCategory.Love, FortuneCategory.Money, FortuneCategory.Work, FortuneCategory.Study, FortuneCategory.Health };

        public static string Label(FortuneCategory category)
        {
            switch (category)
            {
                case FortuneCategory.Love: return "애정운";
                case FortuneCategory.Money: return "금전운";
                case FortuneCategory.Work: return "직장운";
                case FortuneCategory.Study: return "학업운";
                case FortuneCategory.Health: return "건강운";
                default: return "총운";
            }
        }

        /// <summary>The word Naver's panel heading contains ("학업,성적운" for study).</summary>
        public static string NaverKey(FortuneCategory category)
        {
            switch (category)
            {
                case FortuneCategory.Love: return "애정";
                case FortuneCategory.Money: return "금전";
                case FortuneCategory.Work: return "직장";
                case FortuneCategory.Study: return "학업";
                case FortuneCategory.Health: return "건강";
                default: return "총운";
            }
        }

        public static bool TryParse(string value, out FortuneCategory category)
        {
            foreach (var item in All)
                if (string.Equals(item.ToString(), value, StringComparison.Ordinal)) { category = item; return true; }
            category = FortuneCategory.Love;
            return false;
        }
    }

    /// <summary>The event runs through December 2026 on the Seoul calendar: one gift box a day.</summary>
    public static class FortuneCalendar
    {
        public static readonly TimeSpan Seoul = TimeSpan.FromHours(9);
        public const int Year = 2026, Month = 12, Days = 31;
        public static readonly DateTimeOffset StartsAt = new DateTimeOffset(Year, Month, 1, 0, 0, 0, Seoul);
        public static readonly DateTimeOffset EndsAt = StartsAt.AddDays(Days);
        public static bool IsRunning(DateTimeOffset now) => now >= StartsAt && now < EndsAt;

        /// <summary>1-31 while the event runs, otherwise 0.</summary>
        public static int Today(DateTimeOffset now) => IsRunning(now) ? now.ToOffset(Seoul).Day : 0;

        /// <summary>Sunday-first column of 1 December 2026 (a Tuesday).</summary>
        public static int FirstColumn => (int)new DateTime(Year, Month, 1).DayOfWeek;

        public static DateTime Date(int day) => new DateTime(Year, Month, day);

        public static string DayLabel(int day)
        {
            return Month + "월 " + day + "일 (" + "일월화수목금토"[(int)Date(day).DayOfWeek] + ")";
        }

        /// <summary>Accepts "19950315" or "1995-03-15" / "1995.03.15", solar only, from 1940 (Naver's floor) to today.</summary>
        public static bool TryParseBirth(string input, DateTimeOffset now, out string birth)
        {
            birth = null;
            if (string.IsNullOrWhiteSpace(input)) return false;
            var digits = new System.Text.StringBuilder();
            foreach (var c in input) if (c >= '0' && c <= '9') digits.Append(c);
            if (digits.Length != 8) return false;
            if (!DateTime.TryParseExact(digits.ToString(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return false;
            if (date.Year < 1940 || date > now.ToOffset(Seoul).Date) return false;
            birth = digits.ToString();
            return true;
        }

        public static string BirthLabel(string birth)
        {
            return birth != null && birth.Length == 8
                ? birth.Substring(0, 4) + "." + birth.Substring(4, 2) + "." + birth.Substring(6, 2)
                : "";
        }
    }

    /// <summary>
    /// One opened gift box: the one fortune picked that day. Naver only serves today's fortune, so the text is kept
    /// as it was read (<see cref="detail"/>); <see cref="totalTitle"/> is set only when the pick was the overall one.
    /// </summary>
    [Serializable]
    public sealed class FortuneDay
    {
        public int day;
        public string category;
        public string totalTitle;
        public string total;
        public string detail;
        public string openedAtUtc;
        /// <summary>Reward days (1 and 25) carry a bonus box on their result; true once it has been opened.</summary>
        public bool rewardClaimed;
    }

    [Serializable]
    public sealed class FortuneSave
    {
        public int version = 1;
        /// <summary>"m" or "f", as Naver's u1 takes it. Set once and never changed.</summary>
        public string gender;
        /// <summary>Solar yyyyMMdd. Set once and never changed.</summary>
        public string birth;
        public List<FortuneDay> days = new List<FortuneDay>();

        public bool HasProfile => (gender == "m" || gender == "f") && birth != null && birth.Length == 8;

        public FortuneDay Find(int day)
        {
            if (days == null) return null;
            foreach (var item in days) if (item != null && item.day == day) return item;
            return null;
        }
    }

    /// <summary>What Naver returned for one date: the overall fortune plus the five categories.</summary>
    public sealed class FortuneReading
    {
        public string Date;
        public string TotalTitle;
        public string Total;
        public readonly Dictionary<FortuneCategory, string> Details = new Dictionary<FortuneCategory, string>();

        public string Text(FortuneCategory category) => category == FortuneCategory.Total ? Total : Details[category];
    }
}
