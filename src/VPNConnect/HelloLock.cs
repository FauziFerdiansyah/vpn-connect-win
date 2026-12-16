using System;
using System.Threading.Tasks;
using Windows.Security.Credentials.UI;

namespace VPNConnect
{
    /// <summary>
    /// Windows Hello gate for a manual connect: face, fingerprint, or the Windows PIN, verified by the OS.
    /// Any failure (no Hello configured, API missing, cancelled) is reported as not verified/unavailable and
    /// never throws into the UI.
    /// </summary>
    static class HelloLock
    {
        public static async Task<bool> Available()
        {
            try { return await UserConsentVerifier.CheckAvailabilityAsync() == UserConsentVerifierAvailability.Available; }
            catch (Exception) { return false; }
        }

        public static async Task<bool> Verify(string reason)
        {
            try { return await UserConsentVerifier.RequestVerificationAsync(reason) == UserConsentVerificationResult.Verified; }
            catch (Exception) { return false; }
        }
    }
}
