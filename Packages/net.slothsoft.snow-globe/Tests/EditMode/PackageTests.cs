using NUnit.Framework;
using UnityEditor.PackageManager;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class PackageTests {
        [Test]
        public void RuntimeAssemblyBelongsToSnowGlobePackage() {
            var runtime = typeof(AssemblyInfo).Assembly;
            var package = PackageInfo.FindForAssembly(runtime);

            Assert.That(package, Is.Not.Null);
            Assert.That(package.name, Is.EqualTo(AssemblyInfo.ID));
            Assert.That(runtime.GetName().Name, Is.EqualTo(AssemblyInfo.NAMESPACE_RUNTIME));
        }
    }
}
