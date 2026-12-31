using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class MenuTypographyTests {
        const string MENU = "Packages/" + AssemblyInfo.ID + "/Runtime/Menu/";

        [TestCase("yoster.ttf", "Snow Globe")]
        [TestCase("PixelifySans-Regular.otf", "Karte öffnen · Nach Updates suchen · Menü · Straße · ÄÖÜäöü · #0123456789 / 62 % … ± + −")]
        public void MenuIncludesFontWithRequiredCharacters(string file, string sample) {
            string path = MENU + "Fonts/" + file;
            Assert.That(AssetDatabase.GetDependencies(MENU + "MainMenu.uxml"), Does.Contain(path));

            var font = AssetDatabase.LoadAssetAtPath<Font>(path);
            Assert.That(font, Is.Not.Null);
            foreach (char character in sample) {
                Assert.That(font.HasCharacter(character), Is.True, $"{file} is missing '{character}'");
            }
        }
    }
}
