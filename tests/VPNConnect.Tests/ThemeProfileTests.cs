using VPNConnect.Core;
using Xunit;

namespace VPNConnect.Tests
{
    public class ThemeProfileTests
    {
        [Fact]
        public void DisplayNameFallsBackToUsernameHost()
        {
            var p = new VpnProfile { Host = "vpn.example.com", Username = "fauzi" };
            Assert.Equal("fauzi@vpn.example.com", p.DisplayName);
            p.Name = "Kantor";
            Assert.Equal("Kantor", p.DisplayName);
            Assert.Equal("vpn.example.com", new VpnProfile { Host = "vpn.example.com" }.DisplayName);
            Assert.Equal("VPN", new VpnProfile().DisplayName);
        }

        [Fact]
        public void AccentParsesNamesAndDefaultsToOrange()
        {
            Assert.Equal(AccentId.Blue, ThemeTokens.ParseAccent("blue"));
            Assert.Equal(AccentId.Gray, ThemeTokens.ParseAccent("gray"));
            Assert.Equal(AccentId.Orange, ThemeTokens.ParseAccent(""));
            Assert.Equal(AccentId.Orange, ThemeTokens.ParseAccent("plasma"));
            Assert.Equal("purple", ThemeTokens.Name(AccentId.Purple));
        }

        [Theory]
        [InlineData(false)] [InlineData(true)]
        public void EveryAccentMeetsWcagContrast(bool dark)
        {
            foreach (AccentId id in System.Enum.GetValues(typeof(AccentId)))
            {
                var t = ThemeTokens.Tokens(id, dark);
                Assert.True(ThemeTokens.Contrast(t.Ink, t.Background) >= 7, $"ink {id} {dark}");
                Assert.True(ThemeTokens.Contrast(t.InkMuted, t.Background) >= 4.5, $"muted {id} {dark}");
                Assert.True(ThemeTokens.Contrast(t.OnAccent, t.AccentEnd) >= 4.5, $"onAccent {id} {dark}");
                Assert.True(ThemeTokens.Contrast(t.TrackOff, t.Background) >= 3, $"track {id} {dark}");
                var trace = ThemeTokens.DownloadTrace(id, dark);
                Assert.True(ThemeTokens.Contrast(trace, t.Background) >= 4.5, $"trace/bg {id} {dark}");
                Assert.True(ThemeTokens.Contrast(trace, t.Surface) >= 4.5, $"trace/surface {id} {dark}");
            }
        }
    }
}
