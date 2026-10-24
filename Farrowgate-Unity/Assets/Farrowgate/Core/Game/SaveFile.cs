// The save file on disk: the game state wrapped in an envelope with a
// checksum, so a file that was cut short or scrambled is recognised and a
// backup is used instead of loading rubbish.
//
// The platform layer writes saves safely (to a temporary file first, then
// swapped in) and keeps the previous few as backups. This class only deals
// with the text.
using System;
using System.Text;

namespace Farrowgate
{
    public static class SaveFile
    {
        public const int Backups = 3;
        const string Head = "{\"format\":\"farrowgate\",\"check\":\"";
        const string Mid = "\",\"body\":";

        static readonly uint[] Table = MakeTable();

        static uint[] MakeTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        public static uint Crc(string text)
        {
            uint c = 0xFFFFFFFFu;
            var bytes = Encoding.UTF8.GetBytes(text);
            for (int i = 0; i < bytes.Length; i++) c = Table[(c ^ bytes[i]) & 255] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }

        public static string Wrap(JObj state)
        {
            string body = Json.Write(state);
            return Head + Crc(body).ToString("x8") + Mid + body + "}";
        }

        /// The game state inside a save file, or null (with a reason) when
        /// the file is missing, cut short, altered or not a save at all.
        public static JObj Unwrap(string text, out string problem)
        {
            problem = null;
            if (string.IsNullOrEmpty(text))
            {
                problem = "empty";
                return null;
            }
            try
            {
                if (text.StartsWith(Head))
                {
                    int at = text.IndexOf(Mid, Head.Length, StringComparison.Ordinal);
                    if (at < 0 || !text.EndsWith("}"))
                    {
                        problem = "cut short";
                        return null;
                    }
                    string check = text.Substring(Head.Length, at - Head.Length);
                    string body = text.Substring(at + Mid.Length, text.Length - (at + Mid.Length) - 1);
                    if (Crc(body).ToString("x8") != check)
                    {
                        problem = "checksum does not match";
                        return null;
                    }
                    var o = Json.Parse(body) as JObj;
                    if (o == null || !o.Has("p") || !o.Has("w"))
                    {
                        problem = "not a game state";
                        return null;
                    }
                    return o;
                }
                // saves from before the envelope (versions 1 and 2) are plain state
                var legacy = Json.Parse(text) as JObj;
                if (legacy == null || !legacy.Has("p") || !legacy.Has("w"))
                {
                    problem = "not a game state";
                    return null;
                }
                return legacy;
            }
            catch (Exception e)
            {
                problem = "unreadable (" + e.Message + ")";
                return null;
            }
        }
    }
}
