using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace Slothsoft.SnowGlobe.Tests.EditMode {
    [TestFixture]
    sealed class LocalizationTests {
        static StringTableCollection collection => LocalizationEditorSettings.GetStringTableCollection(LocalizedText.TABLE);

        static StringTable Table(string code) => collection.StringTables.Single(t => t.LocaleIdentifier.Code == code);

        [Test]
        public void SavedLanguageTakesPriorityOverDeviceLanguage() {
            var selectors = LocalizationSettings.StartupLocaleSelectors;
            int saved = selectors.FindIndex(s => s is PlayerPrefLocaleSelector);
            int system = selectors.FindIndex(s => s is SystemLocaleSelector);
            Assert.That(saved, Is.GreaterThanOrEqualTo(0).And.LessThan(system));
        }

        [TestCase("en")]
        [TestCase("de")]
        public void LanguageChoicesAlwaysUseTheirOwnNames(string code) {
            var table = Table(code);
            Assert.That(table.GetEntry("menu.language.en").Value, Is.EqualTo("English"));
            Assert.That(table.GetEntry("menu.language.de").Value, Is.EqualTo("Deutsch"));
        }

        [Test]
        public void SupportedLocalesHaveCompleteTranslations() {
            Assert.That(LocalizationEditorSettings.ActiveLocalizationSettings, Is.Not.Null);
            Assert.That(LocalizationSettings.StartupLocaleSelectors.OfType<SpecificLocaleSelector>().Last().LocaleId.Code, Is.EqualTo("en"));
            var english = Table("en");
            var german = Table("de");
            Assert.That(collection.SharedData.Entries, Is.Not.Empty);
            foreach (var key in collection.SharedData.Entries) {
                var source = english.GetEntry(key.Id);
                var translation = german.GetEntry(key.Id);
                Assert.That(source?.Value, Is.Not.Null.And.Not.Empty, key.Key);
                Assert.That(translation?.Value, Is.Not.Null.And.Not.Empty, key.Key);
                Assert.That(translation.IsSmart, Is.EqualTo(source.IsSmart), key.Key);
                Assert.That(Parameters(translation), Is.EquivalentTo(Parameters(source)), key.Key);
            }
        }

        static string[] Parameters(StringTableEntry entry) => Regex.Matches(entry.Value, @"\{(\d+)")
            .Cast<Match>().Select(match => match.Groups[1].Value).Distinct().ToArray();

        [TestCase("de", "1 Kachel geladen", "2 Kacheln geladen", "35,9 MB")]
        [TestCase("en", "1 tile downloaded", "2 tiles downloaded", "35.9 MB")]
        public void CountsAndSizesUseTheTableLocale(string code, string singular, string plural, string size) {
            var table = Table(code);
            string Format(string key, params object[] arguments) =>
                table.GetEntry(key).GetLocalizedString(table.LocaleIdentifier.CultureInfo, arguments, null);

            Assert.That(Format("map.tiles", 1), Is.EqualTo(singular));
            Assert.That(Format("map.tiles", 2), Is.EqualTo(plural));
            Assert.That(Format("update.offer", "develop", 42, 35.9f), Does.Contain("develop").And.Contain("#42").And.Contain(size));
            Assert.That(Format("update.progress", 73), Does.Contain("73"));
            Assert.That(Format("notification.title", "develop/42"), Does.Contain("develop/42"));
        }
    }
}
