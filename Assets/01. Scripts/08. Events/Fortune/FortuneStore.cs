using System;
using System.IO;
using UnityEngine;

namespace DOTORION.Events.Fortune
{
    /// <summary>Keeps the birth date, gender and every opened fortune on this PC only; nothing goes to Supabase.</summary>
    public sealed class FortuneStore
    {
        private readonly string _path;

        public FortuneStore(string directory, string memberId)
        {
            // Backend ids are GUIDs in production; escaping also keeps mock names inside this directory.
            _path = Path.Combine(directory, "fortune-2026-" + Uri.EscapeDataString(memberId ?? "local") + ".json");
        }

        public FortuneSave Load()
        {
            Exception failure = null;
            foreach (var candidate in new[] { _path, _path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    var data = JsonUtility.FromJson<FortuneSave>(File.ReadAllText(candidate));
                    if (data == null) throw new ArgumentException("Empty fortune save");
                    if (data.days == null) data.days = new System.Collections.Generic.List<FortuneDay>();
                    return data;
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException) { failure = e; }
            }
            if (failure != null) throw new IOException("운세 이벤트 저장을 읽지 못했습니다. 기존 파일은 보존됩니다.", failure);
            return new FortuneSave();
        }

        public void Write(FortuneSave save)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(save, true));
            if (File.Exists(_path)) File.Replace(temp, _path, _path + ".bak");
            else File.Move(temp, _path);
        }

        /// <summary>Developer reset: removes the profile and every opened day.</summary>
        public void Delete()
        {
            foreach (var path in new[] { _path, _path + ".bak", _path + ".tmp" })
                if (File.Exists(path)) File.Delete(path);
        }
    }
}
