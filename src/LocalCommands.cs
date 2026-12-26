using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace DisplayDimmer
{
    // Language of the local pipe: one JSON line in, one JSON line out (docs/yerel-baglanti.md), the same as tMonitor.
    // Only brightness can be changed; the input source, colour and settings cannot.
    internal static class LocalCommands
    {
        private const int Version = 1;

        private static string Reply(Dictionary<string, object> body)
        {
            Dictionary<string, object> full = new Dictionary<string, object> { { "surum", Version } };
            foreach (KeyValuePair<string, object> kv in body) full[kv.Key] = kv.Value;
            return new JavaScriptSerializer().Serialize(full);
        }

        private static string Done()
        {
            return Reply(new Dictionary<string, object>());
        }

        private static string Error(string code)
        {
            return Reply(new Dictionary<string, object> { { "hata", code } });
        }

        private static Dictionary<string, object> Parse(byte[] raw)
        {
            if (raw == null) return null;
            try
            {
                string text = new UTF8Encoding(false, true).GetString(raw);
                return new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // False when the field is present but has the wrong type; a missing field gives null.
        private static bool Read<T>(Dictionary<string, object> request, string name, out object value)
        {
            return !request.TryGetValue(name, out value) || value == null || value is T;
        }

        // displays: the enabled displays. set: applies a brightness to one display, or to all when the id is null;
        // returns false when the app could not take the change.
        public static string Answer(byte[] raw, Func<List<DisplayDevice>> displays, Func<string, int, bool> set, Action show)
        {
            Dictionary<string, object> request = Parse(raw);
            object version, action, id, brightness;
            if (request == null
                || !Read<int>(request, "surum", out version) || version == null
                || !Read<string>(request, "islem", out action) || action == null
                || !Read<string>(request, "kimlik", out id)
                || !Read<int>(request, "parlaklik", out brightness))
            {
                return Error("istek");
            }
            if ((int)version != Version) return Error("surum");

            switch ((string)action)
            {
                case "durum":
                    List<object> list = new List<object>();
                    foreach (DisplayDevice d in displays())
                    {
                        list.Add(new Dictionary<string, object>
                        {
                            { "kimlik", d.DeviceName }, { "ad", d.GetDisplayLabel() }, { "dahili", d.IsInternal }, { "parlaklik", d.Brightness }
                        });
                    }
                    return Reply(new Dictionary<string, object> { { "ekranlar", list } });
                case "parlaklik":
                    if (brightness == null || (int)brightness < 0 || (int)brightness > 100) return Error("istek");
                    if (id != null && !displays().Exists(d => d.DeviceName == (string)id)) return Error("kimlik");
                    return set((string)id, (int)brightness) ? Done() : Error("uygulanamadi");
                case "goster":
                    show();
                    return Done();
                default:
                    return Error("islem");
            }
        }
    }
}
