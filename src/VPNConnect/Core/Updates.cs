using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace VPNConnect.Core
{
    /// <summary>A published release on GitHub, reduced to what the updater needs.</summary>
    public sealed class ReleaseInfo
    {
        public string Version, Notes, PageUrl, AssetUrl, AssetName;
        /// <summary>Lowercase hex SHA-256 from GitHub's asset digest; null when GitHub did not provide one.</summary>
        public string Sha256;
    }

    public static class Updates
    {
#pragma warning disable 0649 // Filled in by the JSON serializer.
        [DataContract]
        sealed class Asset
        {
            [DataMember(Name = "name")] public string Name;
            [DataMember(Name = "browser_download_url")] public string Url;
            [DataMember(Name = "digest")] public string Digest;
        }

        [DataContract]
        sealed class Release
        {
            [DataMember(Name = "tag_name")] public string Tag;
            [DataMember(Name = "body")] public string Body;
            [DataMember(Name = "html_url")] public string Page;
            [DataMember(Name = "draft")] public bool Draft;
            [DataMember(Name = "prerelease")] public bool Prerelease;
            [DataMember(Name = "assets")] public Asset[] Assets;
        }
#pragma warning restore 0649

        /// <summary>Parses GET /repos/{owner}/{repo}/releases/latest and picks the first asset with the given suffix.</summary>
        public static ReleaseInfo ParseLatest(string json, string assetSuffix)
        {
            Release release;
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? "")))
                    release = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream);
            }
            catch (Exception) { return null; }
            if (release == null || release.Draft || release.Prerelease || string.IsNullOrEmpty(release.Tag) || release.Assets == null) return null;
            var asset = release.Assets.FirstOrDefault(a => a?.Name != null && a.Url != null && a.Name.EndsWith(assetSuffix, StringComparison.OrdinalIgnoreCase));
            if (asset == null) return null;
            string sha = null;
            var digest = (asset.Digest ?? "").ToLowerInvariant();
            if (digest.StartsWith("sha256:", StringComparison.Ordinal))
            {
                var hex = digest.Substring(7);
                if (hex.Length == 64 && hex.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) sha = hex;
            }
            return new ReleaseInfo
            {
                Version = release.Tag.TrimStart('v', 'V'),
                Notes = release.Body ?? "",
                PageUrl = release.Page,
                AssetUrl = asset.Url,
                AssetName = asset.Name,
                Sha256 = sha,
            };
        }

#pragma warning disable 0649 // Filled in by the JSON serializer.
        [DataContract]
        sealed class Manifest
        {
            [DataMember(Name = "version")] public string Version;
            [DataMember(Name = "asset")] public string Asset;
            [DataMember(Name = "url")] public string Url;
            [DataMember(Name = "sha256")] public string Sha256;
            [DataMember(Name = "notes")] public string Notes;
            [DataMember(Name = "page")] public string Page;
        }
#pragma warning restore 0649

        /// <summary>
        /// Parses latest.json, the small manifest attached to every release. It is fetched as a release download,
        /// which is not subject to the GitHub API's 60-requests-per-hour limit for anonymous clients.
        /// </summary>
        public static ReleaseInfo ParseManifest(string json)
        {
            Manifest m;
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? "")))
                    m = (Manifest)new DataContractJsonSerializer(typeof(Manifest)).ReadObject(stream);
            }
            catch (Exception) { return null; }
            if (m == null || string.IsNullOrEmpty(m.Version) || string.IsNullOrEmpty(m.Url) || string.IsNullOrEmpty(m.Asset)) return null;
            if (!m.Url.StartsWith("https://github.com/FauziFerdiansyah/", StringComparison.Ordinal)) return null;
            var sha = (m.Sha256 ?? "").ToLowerInvariant();
            return new ReleaseInfo
            {
                Version = m.Version.TrimStart('v', 'V'),
                Notes = m.Notes ?? "",
                PageUrl = m.Page,
                AssetUrl = m.Url,
                AssetName = m.Asset,
                Sha256 = sha.Length == 64 && sha.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')) ? sha : null,
            };
        }

        /// <summary>The bullet points of a release body, without Markdown emphasis, for a short "what's new" list.</summary>
        public static string[] Highlights(string body, int limit = 4) =>
            (body ?? "").Replace("\r\n", "\n").Split('\n')
                .Select(l => l.Trim())
                .Where(l => l.StartsWith("- ", StringComparison.Ordinal) || l.StartsWith("* ", StringComparison.Ordinal))
                .Select(l => l.Substring(2).Replace("**", "").Replace("`", ""))
                .Take(limit)
                .ToArray();

        /// <summary>Release notes carry "English / Indonesian" on one line; returns the half for the app's language.</summary>
        public static string Localized(string line, bool indonesian)
        {
            var parts = (line ?? "").Split(new[] { " / " }, StringSplitOptions.None);
            return parts.Length == 2 ? (indonesian ? parts[1] : parts[0]).Trim() : line;
        }

        /// <summary>Just the body of a single release, for the after-update notice.</summary>
        public static string ParseBody(string json)
        {
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? "")))
                    return ((Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(stream))?.Body ?? "";
            }
            catch (Exception) { return ""; }
        }

        /// <summary>True when candidate is a higher dotted version than current ("1.0.10" &gt; "1.0.9"). Anything after a dash is ignored.</summary>
        public static bool IsNewer(string candidate, string current)
        {
            Func<string, int[]> parts = v =>
            {
                var core = (v ?? "").Trim().TrimStart('v', 'V').Split('-')[0];
                if (core.Length == 0) return new int[0];
                return core.Split('.').Select(p => { int n; return int.TryParse(p, out n) ? n : 0; }).ToArray();
            };
            var a = parts(candidate);
            var b = parts(current);
            if (a.Length == 0) return false;
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
                if (x != y) return x > y;
            }
            return false;
        }
    }
}
