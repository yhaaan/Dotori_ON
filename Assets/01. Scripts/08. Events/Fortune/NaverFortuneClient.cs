using System;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DOTORION.Events.Fortune
{
    /// <summary>
    /// Reads the "생년월일 운세" answer Naver search renders. One call returns today's overall fortune plus all five
    /// categories (flick[0]; the later entries are tomorrow, the year and the month). It is Naver's page endpoint,
    /// not a published API, so every unexpected shape is reported as a failure and nothing is saved from it.
    /// </summary>
    public sealed class NaverFortuneClient : IDisposable
    {
        private const string Endpoint = "https://ts-proxy.naver.com/content/apirender.nhn";
        private readonly HttpClient _client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        public async Task<FortuneReading> FetchAsync(string gender, string birth, CancellationToken cancellationToken)
        {
            var url = Endpoint + "?where=nexearch&pkid=387"
                + "&q=" + Uri.EscapeDataString("생년월일 운세")
                + "&u1=" + Uri.EscapeDataString(gender)
                + "&u2=" + Uri.EscapeDataString(birth)
                + "&u3=solar&u4=";
            using (var response = await _client.GetAsync(url, cancellationToken))
            {
                if (!response.IsSuccessStatusCode)
                    throw new FortuneUnavailableException("네이버 운세 응답 오류 (" + (int)response.StatusCode + ")");
                return Parse(await response.Content.ReadAsStringAsync());
            }
        }

        [Serializable]
        private sealed class Response { public string[] flick; }

        private static readonly Regex Panel = new Regex("<dt class=\"blind\">(.*?)</dt>\\s*<dd>(.*?)</dd>", RegexOptions.Singleline);
        private static readonly Regex Title = new Regex("<b>(.*?)</b>", RegexOptions.Singleline);
        private static readonly Regex ResultDate = new Regex("<span class=\"result_date\">(.*?)</span>", RegexOptions.Singleline);
        private static readonly Regex Paragraph = new Regex("<p>(.*?)</p>", RegexOptions.Singleline);
        private static readonly Regex Tag = new Regex("<[^>]+>");
        private static readonly Regex Spaces = new Regex("\\s+");

        public static FortuneReading Parse(string json)
        {
            Response response;
            try { response = JsonUtility.FromJson<Response>(json); }
            catch (ArgumentException) { throw new FortuneUnavailableException("네이버 운세 응답을 읽지 못했습니다."); }
            if (response?.flick == null || response.flick.Length == 0 || string.IsNullOrEmpty(response.flick[0]))
                throw new FortuneUnavailableException("네이버 운세 결과가 비어 있습니다.");

            var reading = new FortuneReading();
            foreach (Match panel in Panel.Matches(response.flick[0]))
            {
                var heading = Clean(panel.Groups[1].Value);
                var body = panel.Groups[2].Value;
                var paragraph = Paragraph.Match(body);
                var text = Clean(paragraph.Success ? paragraph.Groups[1].Value : body);
                if (heading == "총운")
                {
                    var title = Title.Match(body);
                    reading.TotalTitle = title.Success ? Clean(title.Groups[1].Value) : "";
                    var date = ResultDate.Match(body);
                    reading.Date = date.Success ? Clean(date.Groups[1].Value) : null;
                    reading.Total = text;
                    continue;
                }
                foreach (var category in FortuneCategories.Details)
                    if (heading.Contains(FortuneCategories.NaverKey(category)) && !reading.Details.ContainsKey(category))
                        reading.Details[category] = text;
            }

            if (string.IsNullOrEmpty(reading.Total) || reading.Details.Count != FortuneCategories.Details.Length)
                throw new FortuneUnavailableException("네이버 운세 형식이 바뀌어 읽지 못했습니다.");
            return reading;
        }

        private static string Clean(string html) => Spaces.Replace(WebUtility.HtmlDecode(Tag.Replace(html, " ")), " ").Trim();

        public void Dispose() => _client.Dispose();
    }

    public sealed class FortuneUnavailableException : Exception
    {
        public FortuneUnavailableException(string message) : base(message) { }
    }
}
