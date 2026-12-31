/*
 * BetterCAS - captions of its buttons in the interface theme's colour.
 *
 * A button draws its caption in the layout's colour and nothing can change it. Under a
 * theme, the caption of a few buttons of ours (Pronouns and Attraction rows of "Name,
 * age and gender") is shown by a text laid over the button, in the theme's text colour
 * (what the menu does with its rows), and the button's own caption is blanked. The text
 * lets the mouse through, follows the button (place, shown or not, dimmed when disabled)
 * and is "topmost" when the button is. Without a theme nothing is done.
 *
 * A button with a native twin (BetterCASTwinStyle: Pronouns, Attraction, skin filters...)
 * has its text in the twin's 8 state colours as the theme writes them: under the mouse,
 * pressed, selected and disabled each have their own, as on the game's buttons. Other
 * buttons keep the theme's text colour in every state.
 *
 * (The icons of BetterCAS's buttons are drawn like the game's: BetterCASGameIcons.)
 */
using System;
using System.Collections.Generic;
using Sims3.SimIFace;
using Sims3.UI;

namespace BetterCAS
{
    internal static class BetterCASOwnIcons
    {
        // A button draws its caption in the layout's colour and nothing can change it:
        // the caption of a button of ours is shown by a text laid over it instead, in the
        // theme's colour (what the menu does with its rows), and the button's own is
        // blanked. The text follows the button (place, shown or not, dimmed when disabled).
        private const string LabelLayout = "BetterCASLabel";
        internal const uint LabelTextId = 0x0BCA2711U;

        private sealed class Label
        {
            internal Button Button;
            internal Text Text;
            internal Layout Layout;
            internal uint[] Colors;   // the twin's 8 state colours, or null
        }

        private static readonly List<Label> sLabels = new List<Label>();

        internal static void Caption(Button button)
        {
            try
            {
                if (button == null || button.Disposed || !BetterCASThemeText.Themed())
                {
                    return;
                }
                // Compared with ==: the game can hand back a NEW C# object for the same button
                // (it keeps the objects of the last 100 plain windows only), and the rows of
                // "Name, age and gender" look their buttons up again at each refresh: a second
                // label was laid over a button that had one.
                foreach (Label known in sLabels)
                {
                    if (known.Button == button)
                    {
                        return;
                    }
                }
                WindowBase parent = button.Parent;
                if (parent == null)
                {
                    return;
                }
                Layout layout = UIManager.LoadLayout(ResourceKey.CreateUILayoutKey(LabelLayout, 0U));
                WindowBase root = layout != null ? layout.GetWindowByExportID(1) : null;
                Text text = root != null ? root.GetChildByID(LabelTextId, true) as Text : null;
                if (text == null)
                {
                    if (layout != null)
                    {
                        layout.Shutdown();
                    }
                    return;   // an older package without the layout: the caption stays as it is
                }
                root.RemoveChild(text);
                parent.AddChild(text);
                text.Topmost = button.Topmost;
                text.TextColor = BetterCASThemeText.Ink();
                BetterCASBorrow.IgnoreMouse(text);
                Label label = new Label();
                label.Button = button;
                label.Text = text;
                label.Layout = layout;
                label.Colors = BetterCASTwinStyle.TextColors(button.ID);
                sLabels.Add(label);
                Follow(label);
                text.MoveToFront();
            }
            catch (Exception bcError)
            {
                BetterCASLog.Error("BetterCASOwnIcons.Caption", bcError);
            }
        }

        private static void Follow(Label label)
        {
            Button button = label.Button;
            Text text = label.Text;
            string caption = button.Caption;
            if (!string.IsNullOrEmpty(caption))
            {
                text.Caption = caption;        // set by code after the label was made: taken over
                button.Caption = string.Empty;
            }
            if (text.Area != button.Area)
            {
                text.Area = button.Area;
                text.MoveToFront();
            }
            bool shown = button.Visible && button.Parent != null;
            if (text.Visible != shown)
            {
                text.Visible = shown;
            }
            if (label.Colors != null)
            {
                Color wanted = new Color(label.Colors[BetterCASTwinStyle.StateIndex(button)]);
                if (text.TextColor != wanted)
                {
                    text.TextColor = wanted;
                }
            }
            Color shade = new Color(button.Enabled || label.Colors != null ? 0xffffffffU : 0x73ffffffU);
            if (text.ShadeColor != shade)
            {
                text.ShadeColor = shade;
            }
        }

        // Every few frames: the labels follow their buttons.
        internal static void Sync()
        {
            for (int i = sLabels.Count - 1; i >= 0; i--)
            {
                Label label = sLabels[i];
                try
                {
                    if (label.Button.Disposed || label.Text.Disposed)
                    {
                        if (!label.Text.Disposed)
                        {
                            label.Text.Visible = false;
                        }
                        sLabels.RemoveAt(i);
                        BetterCASBorrow.Drop(label.Layout);
                        continue;
                    }
                    Follow(label);
                }
                catch (Exception bcError)
                {
                    BetterCASLog.Error("BetterCASOwnIcons.Sync", bcError);
                    sLabels.RemoveAt(i);
                }
            }
        }

        // When the side sheet of Create-a-Sim goes: the labels of buttons that are gone are let go.
        internal static void Forget()
        {
            for (int i = sLabels.Count - 1; i >= 0; i--)
            {
                Label label = sLabels[i];
                if (label.Button.Disposed || label.Text.Disposed)
                {
                    try
                    {
                        if (!label.Text.Disposed)
                        {
                            label.Text.Visible = false;
                        }
                    }
                    catch (Exception)
                    {
                    }
                    sLabels.RemoveAt(i);
                    BetterCASBorrow.Drop(label.Layout);
                }
            }
        }

        // Create-a-Sim has closed (BetterCASMemory.Release): the buttons of its screens are
        // gone, and their labels with them (the game does not mark those windows as
        // disposed: the labels were kept for good). Their layouts are shut down, nothing of
        // them is kept; the windows themselves are not touched.
        internal static void Release()
        {
            foreach (Label label in sLabels)
            {
                BetterCASBorrow.Drop(label.Layout);
            }
            sLabels.Clear();
        }
    }
}
