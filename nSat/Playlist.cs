using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace nSat
{
    public sealed class Channel
    {
        public string Name { get; set; }
        public string Group { get; set; }
        public Uri Url { get; set; }
        public bool IsFavorite { get; set; }
        public string Star => IsFavorite ? "★" : "";
    }

    public static class Playlist
    {
        private static readonly Regex GroupAttr =
            new Regex("group-title=\"([^\"]*)\"", RegexOptions.IgnoreCase);

        public static List<Channel> Parse(string text, Uri source)
        {
            var channels = new List<Channel>();
            if (string.IsNullOrWhiteSpace(text)) return channels;

            // Adres prowadzi wprost do strumienia HLS, a nie do listy kanałów.
            if (text.Contains("#EXT-X-"))
            {
                channels.Add(new Channel { Name = "Strumień", Group = "", Url = source });
                return channels;
            }

            string name = null, group = "";
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim().TrimStart('\uFEFF');
                    if (line.Length == 0) continue;

                    if (line.StartsWith("#EXTINF:", StringComparison.OrdinalIgnoreCase))
                    {
                        var m = GroupAttr.Match(line);
                        if (m.Success) group = m.Groups[1].Value;
                        name = TitleOf(line);
                    }
                    else if (line.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase))
                    {
                        group = line.Substring(8).Trim();
                    }
                    else if (line[0] != '#')
                    {
                        Uri url;
                        // Zwykły tekst (np. strona błędu HTML) nie jest kanałem.
                        if (line[0] != '<' && Uri.TryCreate(source, line, out url)
                            && (name != null || line.Contains("://")))
                        {
                            channels.Add(new Channel
                            {
                                Name = string.IsNullOrEmpty(name) ? line : name,
                                Group = group,
                                Url = url
                            });
                        }
                        name = null;
                        group = "";
                    }
                }
            }
            return channels;
        }

        // Nazwa stoi po pierwszym przecinku, który nie jest w cudzysłowie.
        private static string TitleOf(string line)
        {
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') quoted = !quoted;
                else if (line[i] == ',' && !quoted) return line.Substring(i + 1).Trim();
            }
            return "";
        }
    }
}
