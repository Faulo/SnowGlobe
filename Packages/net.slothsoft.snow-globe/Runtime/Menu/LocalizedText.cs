using UnityEngine.Localization;
using UnityEngine.UIElements;

namespace Slothsoft.SnowGlobe {
    static class LocalizedText {
        public const string TABLE = "SnowGlobe";

        // Keep the binding live across locale changes, including while a download is in progress.
        public static void Localize(this TextElement element, string key, params object[] arguments) {
            if (element.GetBinding(nameof(TextElement.text)) is LocalizedString current
                && current.TableEntryReference.Key == key) {
                if (arguments.Length > 0) {
                    current.Arguments = arguments;
                    current.RefreshString();
                }
                return;
            }
            element.SetBinding(nameof(TextElement.text), new LocalizedString(TABLE, key) { Arguments = arguments });
        }
    }
}
