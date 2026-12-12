using System;
using System.Collections.Generic;
using System.Linq;
using VPNConnect.Core;
using Xunit;

public class CoreTests
{
    const string RfcSeed = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Fact]
    public void TotpMatchesRfc6238()
    {
        Assert.Equal("287082", Totp.Code(RfcSeed, 59));
        Assert.Equal("081804", Totp.Code(RfcSeed, 1111111109));
        Assert.Equal("005924", Totp.Code(RfcSeed, 1234567890));
        Assert.Equal("279037", Totp.Code(RfcSeed, 2000000000));
    }

    [Fact]
    public void TotpRejectsBadSeeds()
    {
        Assert.Null(Totp.Code("", 59));
        Assert.Null(Totp.Code("not base32!", 59));
        Assert.Equal("287082", Totp.Code("gezd gnbv gy3t qojq gezd gnbv gy3t qojq", 59));
        Assert.Equal(1, Totp.SecondsRemaining(59));
        Assert.Equal(30, Totp.SecondsRemaining(60));
    }

    [Fact]
    public void Scrv1()
    {
        Assert.Equal("SCRV1:cGFzcw==:MTIzNDU2", Totp.Scrv1Password("pass", "123456"));
    }

    [Fact]
    public void ParsesManagementLines()
    {
        Assert.Equal(EventKind.Hold, ManagementEvent.Parse(">HOLD:Waiting for hold release:0").Kind);
        var need = ManagementEvent.Parse(">PASSWORD:Need 'Auth' username/password SC:1,Enter code");
        Assert.Equal(EventKind.PasswordNeeded, need.Kind);
        Assert.Equal("Auth", need.Name);
        Assert.Equal(EventKind.PasswordFailed, ManagementEvent.Parse(">PASSWORD:Verification Failed: 'Auth'").Kind);
        Assert.Equal(EventKind.Other, ManagementEvent.Parse(">PASSWORD:Auth-Token:abc").Kind);
        var state = ManagementEvent.Parse(">STATE:1700000000,CONNECTED,SUCCESS,10.8.0.6,203.0.113.9,9443,,");
        Assert.Equal(EventKind.State, state.Kind);
        Assert.Equal("CONNECTED", state.Name);
        Assert.Equal("10.8.0.6", state.LocalIp);
        Assert.Null(ManagementEvent.Parse(">STATE:1700000000,WAIT,,,,,,").LocalIp);
        var bytes = ManagementEvent.Parse(">BYTECOUNT:1024,2048");
        Assert.Equal(1024UL, bytes.Rx);
        Assert.Equal(2048UL, bytes.Tx);
        Assert.Equal(EventKind.Other, ManagementEvent.Parse(">BYTECOUNT:x,1").Kind);
        Assert.Equal("boom", ManagementEvent.Parse(">FATAL:boom").Detail);
        var log = ManagementEvent.Parse(">LOG:1700000000,I,TCP: connect to [AF_INET]127.0.0.1:1 failed, will try again");
        Assert.Equal(EventKind.Log, log.Kind);
        Assert.Equal("I", log.Name);
        Assert.Equal("TCP: connect to [AF_INET]127.0.0.1:1 failed, will try again", log.Detail);
        Assert.Equal("\"a\\\\b\\\"c\"", ManagementEvent.Quote("a\\b\"c"));
    }

    [Fact]
    public void MapsStatesAndBackoff()
    {
        Assert.Equal(Phase.Connected, PhaseInfo.FromOpenVpnState("CONNECTED"));
        Assert.Equal(Phase.Connecting, PhaseInfo.FromOpenVpnState("TCP_CONNECT"));
        Assert.Null(PhaseInfo.FromOpenVpnState("EXITING"));
        Assert.Equal(new[] { 0, 2, 5, 10, 20, 30, 60, 60 }, Enumerable.Range(0, 8).Select(Supervision.Backoff).ToArray());
        Assert.Equal(0, Supervision.Backoff(-1));
        Assert.True(Phase.Reconnecting.IsActive());
        Assert.False(Phase.Failed.IsActive());
    }

    [Fact]
    public void BuildsConfigWithoutOwnedLines()
    {
        var profile = "client\r\ndev tun\r\nremote old.example 1194 udp\r\nproto udp\r\nauth-user-pass creds.txt\r\n# remote kept-comment\r\n"
                      + "<connection>\r\nremote other 1\r\n</connection>\r\n<ca>\r\n-----BEGIN CERTIFICATE-----\r\nremote inside-ca\r\n-----END CERTIFICATE-----\r\n</ca>\r\nverb 4\r\n";
        var cfg = ConfigBuilder.Build(profile, "vpn.example.com", "9443", "tcp-client", 50123, @"C:\Users\A B\AppData\Local\VPNConnect\mgmt.pw");
        Assert.DoesNotContain("old.example", cfg);
        Assert.DoesNotContain("remote other", cfg);
        Assert.DoesNotContain("creds.txt", cfg);
        Assert.DoesNotContain("verb 4", cfg);
        Assert.Contains("# remote kept-comment", cfg);
        Assert.Contains("remote inside-ca", cfg);
        Assert.Contains("remote vpn.example.com 9443 tcp-client\r\n", cfg);
        Assert.Contains("management 127.0.0.1 50123 \"C:\\\\Users\\\\A B\\\\AppData\\\\Local\\\\VPNConnect\\\\mgmt.pw\"\r\n", cfg);
        Assert.Contains("management-query-passwords", cfg);
        Assert.Contains("auth-user-pass\r\n", cfg);
        Assert.Throws<ArgumentException>(() => ConfigBuilder.Build("", "bad host; x", "1", "udp", 1, "p"));
        Assert.Throws<ArgumentException>(() => ConfigBuilder.Build("", "h", "70000", "udp", 1, "p"));
        Assert.Throws<ArgumentException>(() => ConfigBuilder.Build("", "h", "1", "icmp", 1, "p"));
    }

    [Fact]
    public void ParsesServiceReplies()
    {
        int pid;
        string error;
        Assert.True(ConfigBuilder.ParseServiceReply("0x00000000\n0x00001a2b\nProcess ID", out pid, out error));
        Assert.Equal(0x1a2b, pid);
        Assert.False(ConfigBuilder.ParseServiceReply("0x20000000\nYou have specified a config file location\nGetStartupData\0", out pid, out error));
        Assert.Contains("config file location", error);
        Assert.Contains("0x20000000", error);
        Assert.False(ConfigBuilder.ParseServiceReply("garbage", out pid, out error));
        Assert.Equal("--config \"C:\\x y\\a.ovpn\"", ConfigBuilder.ServiceOptions("C:\\x y\\a.ovpn"));
    }

    [Fact]
    public void RateSeriesComputesRatesAndTotals()
    {
        var series = new RateSeries(3);
        var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        series.Record(1000, 100, t0);
        series.Record(3000, 600, t0.AddSeconds(2));
        Assert.Single(series.Samples);
        Assert.Equal(1000, series.Samples[0].Down);
        Assert.Equal(250, series.Samples[0].Up);
        Assert.Equal(2, series.Samples[0].Period);
        series.Record(10, 10, t0.AddSeconds(3));
        Assert.Single(series.Samples);
        for (int i = 4; i < 10; i++) series.Record((ulong)(10 + i), 10, t0.AddSeconds(i));
        Assert.Equal(3, series.Samples.Count);
        Assert.Equal(2009UL, series.TotalDown);
        series.Reset();
        Assert.Empty(series.Samples);
        Assert.Equal(0UL, series.TotalDown);
    }

    [Fact]
    public void FormatsNumbers()
    {
        Assert.Equal("512 B", Format.Bytes(512));
        Assert.Equal("1.5 KB", Format.Bytes(1536));
        Assert.Equal("100 MB", Format.Bytes(100UL * 1024 * 1024));
        Assert.Equal("2.0 KB/s", Format.Rate(2048));
        Assert.Equal("01:01:01", Format.Clock(3661));
        Assert.Equal("00:00:00", Format.Clock(-5));
    }

    [Fact]
    public void ChartMathMatchesOtherApps()
    {
        Assert.Equal(0, ChartMath.Lens(0), 9);
        Assert.Equal(1, ChartMath.Lens(1), 9);
        Assert.Equal(0.5, ChartMath.Lens(0.5), 9);
        for (double f = 0.01; f < 1; f += 0.01) Assert.InRange(ChartMath.Lens(f), 0, 1);
        Assert.Equal(ChartMath.MaxGain, ChartMath.Gain(0.5), 6);
        Assert.Equal(1, ChartMath.Gain(0), 6);
        Assert.Equal(0, ChartMath.Envelope(0));
        Assert.Equal(0, ChartMath.Envelope(1));
        Assert.True(ChartMath.Envelope(0.5) > 0.9);
        var edge = new DateTime(2026, 1, 1, 0, 1, 0, DateTimeKind.Utc);
        Assert.Equal(1, ChartMath.Position(edge, edge), 9);
        Assert.Equal(0, ChartMath.Position(edge.AddSeconds(-60), edge), 9);
    }

    [Fact]
    public void ImportsCliScript()
    {
        var script = "#!/bin/bash\nTOTP_SEED=\"FAKESEEDFAKESEED\"\nexport VPN_USERNAME='someone'\nVPN_PASSWORD=\"p@ss=word#1\"\n"
                     + "VPN_REMOTE_HOST=203.0.113.9 # trailing comment\nVPN_REMOTE_PORT=9443\nVPN_REMOTE_PROTO=tcp-client\nVPN_USERNAME=\"ignored\"\n";
        var cfg = CliImport.Parse(script);
        Assert.Equal("FAKESEEDFAKESEED", cfg.TotpSeed);
        Assert.Equal("someone", cfg.Username);
        Assert.Equal("p@ss=word#1", cfg.Password);
        Assert.Equal("203.0.113.9", cfg.Host);
        Assert.Equal("9443", cfg.Port);
        Assert.Equal("tcp-client", cfg.Proto);
    }

    [Fact]
    public void PicksPhysicalNetwork()
    {
        var list = new List<NetCandidate>
        {
            new NetCandidate { Name = "Local Area Connection", Description = "TAP-Windows Adapter V9", IsUp = true, Rank = 0, Ipv4 = "10.8.0.6", Gateway = "10.8.0.1" },
            new NetCandidate { Name = "OpenVPN Data Channel Offload", Description = "ovpn-dco", IsUp = true, Rank = 0, Ipv4 = "172.27.0.2", Gateway = "172.27.0.1" },
            new NetCandidate { Name = "Wi-Fi", Description = "Intel Wireless", IsUp = true, Rank = 1, Ipv4 = "192.168.1.9", Gateway = "192.168.1.1" },
            new NetCandidate { Name = "Ethernet", Description = "Realtek", IsUp = false, Rank = 0, Ipv4 = "192.168.2.3", Gateway = "192.168.2.1" },
            new NetCandidate { Name = "vEthernet (WSL)", Description = "Hyper-V Virtual Ethernet Adapter", IsUp = true, Rank = 0, Ipv4 = "172.20.0.1", Gateway = "172.20.0.254" },
        };
        Assert.Equal("Wi-Fi:192.168.1.9>192.168.1.1", NetPick.Fingerprint(list));
        list[3].IsUp = true;
        Assert.Equal("Ethernet:192.168.2.3>192.168.2.1", NetPick.Fingerprint(list));
        Assert.Equal("", NetPick.Fingerprint(list.Take(2)));
        // Inside a virtual machine the real NIC is a Hyper-V Network Adapter; only the host's vEthernet switch is virtual.
        var guest = new NetCandidate { Name = "Ethernet", Description = "Microsoft Hyper-V Network Adapter", IsUp = true, Rank = 0, Ipv4 = "10.1.0.4", Gateway = "10.1.0.1" };
        Assert.Equal("Ethernet:10.1.0.4>10.1.0.1", NetPick.Fingerprint(new[] { guest, list[4] }));
    }

    [Fact]
    public void ComparesVersions()
    {
        Assert.True(Updates.IsNewer("1.0.2", "1.0.1"));
        Assert.True(Updates.IsNewer("v1.0.10", "1.0.9"));
        Assert.True(Updates.IsNewer("1.1", "1.0.9"));
        Assert.False(Updates.IsNewer("1.0.1", "1.0.1"));
        Assert.False(Updates.IsNewer("1.0", "1.0.0"));
        Assert.False(Updates.IsNewer("1.0.0", "1.0.1"));
        Assert.False(Updates.IsNewer("", "1.0.0"));
        Assert.False(Updates.IsNewer("1.0.1-beta", "1.0.1"));
    }

    [Fact]
    public void ParsesLatestRelease()
    {
        var json = "{\"tag_name\":\"v1.0.2\",\"body\":\"Notes\",\"html_url\":\"https://github.com/o/r/releases/tag/v1.0.2\",\"draft\":false,\"prerelease\":false,\"assets\":["
                   + "{\"name\":\"notes.txt\",\"browser_download_url\":\"https://example.com/notes.txt\",\"digest\":null},"
                   + "{\"name\":\"VPN-Connect-Setup-1.0.2.exe\",\"browser_download_url\":\"https://example.com/s.exe\",\"digest\":\"sha256:BFE7714B56277BBC7695E47F7ACFC73C7B8B1F5144886E6CE106F22568085C4A\",\"size\":1}],\"extra\":{\"x\":1}}";
        var r = Updates.ParseLatest(json, ".exe");
        Assert.NotNull(r);
        Assert.Equal("1.0.2", r.Version);
        Assert.Equal("VPN-Connect-Setup-1.0.2.exe", r.AssetName);
        Assert.Equal("https://example.com/s.exe", r.AssetUrl);
        Assert.Equal("bfe7714b56277bbc7695e47f7acfc73c7b8b1f5144886e6ce106f22568085c4a", r.Sha256);
        Assert.Null(Updates.ParseLatest(json, ".dmg"));
        Assert.Null(Updates.ParseLatest(json.Replace("\"prerelease\":false", "\"prerelease\":true"), ".exe"));
        Assert.Null(Updates.ParseLatest("not json", ".exe"));
    }

    [Fact]
    public void ReadsServerFromProfile()
    {
        var a = ProfileInfo.Parse("client\r\ndev tun\r\n# remote commented.example 1\r\nremote vpn.example.com 9443 tcp\r\nremote backup.example 1194 udp\r\n");
        Assert.Equal("vpn.example.com", a.Host);
        Assert.Equal("9443", a.Port);
        Assert.Equal("tcp-client", a.Proto);
        var b = ProfileInfo.Parse("proto tcp-client\nport 443\nremote 203.0.113.9\n");
        Assert.Equal("203.0.113.9", b.Host);
        Assert.Equal("443", b.Port);
        Assert.Equal("tcp-client", b.Proto);
        var c = ProfileInfo.Parse("<connection>\nremote 10.0.0.1 1195 udp6\n</connection>\n");
        Assert.Equal("10.0.0.1", c.Host);
        Assert.Equal("udp", c.Proto);
        var d = ProfileInfo.Parse("client\n");
        Assert.Equal("", d.Host);
        Assert.Equal("1194", d.Port);
        Assert.Equal("udp", d.Proto);
    }

    [Fact]
    public void ParsesReleaseManifest()
    {
        var json = "{\"version\":\"1.0.9\",\"asset\":\"VPN-Connect-Setup-1.0.9.exe\",\"url\":\"https://github.com/FauziFerdiansyah/vpn-connect-win/releases/download/v1.0.9/VPN-Connect-Setup-1.0.9.exe\",\"sha256\":\"BFE7714B56277BBC7695E47F7ACFC73C7B8B1F5144886E6CE106F22568085C4A\",\"notes\":\"- a / b\",\"page\":\"https://github.com/FauziFerdiansyah/vpn-connect-win/releases/tag/v1.0.9\"}";
        var r = Updates.ParseManifest(json);
        Assert.Equal("1.0.9", r.Version);
        Assert.Equal("bfe7714b56277bbc7695e47f7acfc73c7b8b1f5144886e6ce106f22568085c4a", r.Sha256);
        Assert.Equal("- a / b", r.Notes);
        Assert.Null(Updates.ParseManifest(json.Replace("https://github.com/FauziFerdiansyah/", "https://evil.example/")));
        Assert.Null(Updates.ParseManifest("nope"));
    }

    [Fact]
    public void ExtractsReleaseHighlights()
    {
        var body = "## What's new\r\n- **Faster** updates\n* Fixed `bug`\nplain line\n- third\n- fourth\n- fifth";
        Assert.Equal(new[] { "Faster updates", "Fixed bug", "third", "fourth" }, Updates.Highlights(body));
        Assert.Empty(Updates.Highlights(null));
        Assert.Equal("Pembaruan lebih cepat", Updates.Localized("Faster updates / Pembaruan lebih cepat", true));
        Assert.Equal("Faster updates", Updates.Localized("Faster updates / Pembaruan lebih cepat", false));
        Assert.Equal("Only one", Updates.Localized("Only one", true));
        Assert.Equal("x", Updates.ParseBody("{\"tag_name\":\"v1\",\"body\":\"x\"}"));
    }

    static string Hex(byte[] b) => BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();

    [Fact]
    public void Pbkdf2Sha256MatchesPublishedVectors()
    {
        var pw = System.Text.Encoding.ASCII.GetBytes("password");
        var salt = System.Text.Encoding.ASCII.GetBytes("salt");
        Assert.Equal("120fb6cffcf8b32c43e7225256c4f837a86548c92ccc35480805987cb70be17b", Hex(Backup.Pbkdf2Sha256(pw, salt, 1, 32)));
        Assert.Equal("c5e478d59288c841aa530db6845c4c8d962893a001ce4e11a4963873aa98134a", Hex(Backup.Pbkdf2Sha256(pw, salt, 4096, 32)));
    }

    [Fact]
    public void OpensTheReferenceVpncFile()
    {
        // Made with Python + OpenSSL from the spec, so every platform proves it reads the same format.
        var data = Backup.Decrypt(System.IO.File.ReadAllText("reference.vpnc"), "correct horse battery staple");
        Assert.Equal("vpn.example.com", data.Server.Host);
        Assert.Equal("443", data.Server.Port);
        Assert.Equal("tcp-client", data.Server.Proto);
        Assert.Equal("someone", data.Account.Username);
        Assert.Equal("p@ss=word#1", data.Account.Password);
        Assert.Equal(RfcSeed, data.Account.TotpSeed);
        Assert.Equal("client.ovpn", data.Profile.Name);
        Assert.Contains("<ca>", data.Profile.Content);
        Assert.True(data.Preferences.AutoConnect);
        Assert.Equal("dark", data.Preferences.Theme);
        var mac = Backup.Decrypt(System.IO.File.ReadAllText("mac.vpnc"), "correct horse battery staple");
        Assert.Equal("macos", mac.ExportedFrom);
        Assert.Equal("from-mac", mac.Account.Username);
        Assert.Equal("m@c pass", mac.Account.Password);
        Assert.Equal("work.ovpn", mac.Profile.Name);
        Assert.Equal("light", mac.Preferences.Theme);
        var wrong = Assert.Throws<BackupException>(() => Backup.Decrypt(System.IO.File.ReadAllText("reference.vpnc"), "wrong passphrase!"));
        Assert.True(wrong.WrongPassword);
    }

    [Fact]
    public void BackupRoundTripsAndDetectsTampering()
    {
        var data = new BackupData { ExportedFrom = "windows" };
        data.Server.Host = "vpn.example.com";
        data.Account.Password = "secret \"quoted\" ü";
        data.Profile = new BackupProfile { Name = "a.ovpn", Content = "client\r\n" };
        var file = Backup.Encrypt(data, "long enough pass", 1000);
        Assert.DoesNotContain("secret", file);
        Assert.DoesNotContain("vpn.example.com", file);
        var back = Backup.Decrypt(file, "long enough pass");
        Assert.Equal("secret \"quoted\" ü", back.Account.Password);
        Assert.Equal("client\r\n", back.Profile.Content);
        var tampered = file.Replace("\"data\":\"", "\"data\":\"AAAA");
        Assert.Throws<BackupException>(() => Backup.Decrypt(tampered, "long enough pass"));
        Assert.Throws<BackupException>(() => Backup.Decrypt("{}", "x"));
        Assert.Throws<ArgumentException>(() => Backup.Encrypt(data, "short"));
    }

    [Fact]
    public void ThemeContrastMeetsWcag()
    {
        foreach (var t in new[] { ThemeTokens.Light, ThemeTokens.Dark })
        {
            foreach (var bg in new[] { t.Background, t.Surface })
            {
                Assert.True(ThemeTokens.Contrast(t.Ink, bg) >= 7);
                Assert.True(ThemeTokens.Contrast(t.InkMuted, bg) >= 4.5);
                Assert.True(ThemeTokens.Contrast(t.Danger, bg) >= 4.5);
                Assert.True(ThemeTokens.Contrast(t.AccentStrong, bg) >= 3);
            }
            Assert.True(ThemeTokens.Contrast(t.OnAccent, t.Accent) >= 4.5);
        }
    }
}
