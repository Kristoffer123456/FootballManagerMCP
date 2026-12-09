using FootballManager.Plugin.Data;
using FootballManager.Plugin.Writes;
using SI.Bindable;
using UnityEngine.UIElements;

namespace FootballManager.Plugin.Inspection;

// Presses a button of the game's UI from inside the game, without a mouse: the element is a /ui path, the button is it
// or its nearest SIButton ancestor. "simulate" calls SIButton.SimulateButtonClick, "submit" SIButton.Submit (as the
// keyboard does). Used to answer the game's confirmation dialog. A slimmed port of the vinicius fork's ClickProbe: only
// buttons, so a path that lands on anything else (a link, a tile) is refused rather than acted on. A dropdown is the one
// exception, to read its rows as the game labels them: "open" calls SIDropdown.ShowDropdown on it or its nearest
// SIDropdown ancestor, "close" SIDropdown.HideDropdown; neither picks a row.
internal static class ClickProbe
{
    public static async Task<string> ClickAsync(string? path, string? how, bool confirmed, bool dryRun, TimeSpan timeout)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("Pass path=, a /ui path such as 0/3/0/1.");
        }

        how ??= "simulate";

        if (how is not ("simulate" or "submit" or "open" or "close"))
        {
            throw new ArgumentException("how= is simulate or submit, or open or close for a dropdown.");
        }

        if (!dryRun)
        {
            await WriteGuard.EnsureAllowedAsync(confirmed, timeout);
        }

        return await MainThreadDispatcher.RunAsync(() =>
        {
            var element = UiDocuments.Resolve(path);

            if (how is "open" or "close")
            {
                var dropdown = FindDropdown(element) ?? throw new ArgumentException($"No SIDropdown at or above {path}.");

                if (!dryRun)
                {
                    if (how == "open")
                    {
                        dropdown.ShowDropdown();
                    }
                    else
                    {
                        dropdown.HideDropdown();
                    }
                }

                return Json.Serialize(new Dictionary<string, object?>
                {
                    ["element"] = $"{element.GetIl2CppType().Name}#{element.name}",
                    ["dropdown"] = $"{dropdown.GetIl2CppType().Name}#{dropdown.name}",
                    ["how"] = how,
                    ["pressed"] = !dryRun
                });
            }

            var button = FindButton(element) ?? throw new ArgumentException($"No SIButton at or above {path}.");

            if (!dryRun)
            {
                if (how == "simulate")
                {
                    button.SimulateButtonClick(false);
                }
                else
                {
                    button.Submit();
                }
            }

            return Json.Serialize(new Dictionary<string, object?>
            {
                ["element"] = $"{element.GetIl2CppType().Name}#{element.name}",
                ["button"] = $"{button.GetIl2CppType().Name}#{button.name} '{button.text}'",
                ["canSubmit"] = button.CanSubmit,
                ["how"] = how,
                ["pressed"] = !dryRun
            });
        });
    }

    private static SIDropdown? FindDropdown(VisualElement? element)
    {
        while (element is not null)
        {
            if (element.TryCast<SIDropdown>() is { } dropdown)
            {
                return dropdown;
            }

            element = element.hierarchy.parent;
        }

        return null;
    }

    private static SIButton? FindButton(VisualElement? element)
    {
        while (element is not null)
        {
            if (element.TryCast<SIButton>() is { } button)
            {
                return button;
            }

            element = element.hierarchy.parent;
        }

        return null;
    }
}
