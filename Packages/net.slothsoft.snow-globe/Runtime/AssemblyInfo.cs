using System.Runtime.CompilerServices;
using Slothsoft.SnowGlobe;

[assembly: InternalsVisibleTo(AssemblyInfo.NAMESPACE_TESTS_EDITMODE)]
[assembly: InternalsVisibleTo(AssemblyInfo.NAMESPACE_TESTS_PLAYMODE)]

namespace Slothsoft.SnowGlobe {
    static class AssemblyInfo {
        public const string ID = "net.slothsoft.snow-globe";

        public const string NAMESPACE_RUNTIME = "Slothsoft.SnowGlobe";
        public const string NAMESPACE_TESTS_EDITMODE = NAMESPACE_RUNTIME + ".Tests.EditMode";
        public const string NAMESPACE_TESTS_PLAYMODE = NAMESPACE_RUNTIME + ".Tests.PlayMode";
    }
}
