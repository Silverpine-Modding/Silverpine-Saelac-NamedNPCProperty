using System;

namespace NamedNPCProperty;

internal static class PropertyNameInput
{
    internal static void ExtendFloorValidation(string labelText, ref Predicate<string> validateCallback, Action<string> submitCallback)
    {
        if (!Plugin.EnabledSetting.Value || labelText != "Enter Area Name" ||
            submitCallback?.Target is not GrassTileHandler || validateCallback == null) return;
        var original = validateCallback;
        validateCallback = value => original(value) || (value != null && original(value
            .Replace('-', ' ').Replace('\u2013', ' ').Replace('\u2014', ' ').Replace('\u2019', '\'')));
    }
}
