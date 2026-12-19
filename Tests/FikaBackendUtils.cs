// Stand-in for the optional Fika property without initializing Unity in the test process.
namespace Fika.Core.Main.Utils;

internal static class FikaBackendUtils
{
    public static bool IsTutorial { get; internal set; }
}
