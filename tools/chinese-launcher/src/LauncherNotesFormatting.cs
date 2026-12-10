using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed partial class ChineseLauncher
{
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);

    private static readonly Regex NoteInlineMarkup = new Regex(
        @"(\*\*.+?\*\*|`[^`\r\n]+`|\[[^\]\r\n]+\]\([^\)\r\n]+\)|(?<!\*)\*[^*\r\n]+\*(?!\*))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static void RenderReleaseNotes(RichTextBox box, string body)
    {
        Font normalFont = box.Font;
        Font boldFont = new Font(normalFont, FontStyle.Bold);
        Font italicFont = new Font(normalFont, FontStyle.Italic);
        Font titleFont = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
        Font headingFont = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold);
        Font smallHeadingFont = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
        Font codeFont = new Font("Consolas", 9F, FontStyle.Regular);
        Color normalColor = Color.FromArgb(39, 48, 61);
        Color titleColor = Color.FromArgb(24, 53, 86);
        Color headingColor = Color.FromArgb(20, 105, 92);
        Color quoteColor = Color.FromArgb(75, 85, 99);
        Color codeColor = Color.FromArgb(120, 53, 15);
        Color codeBack = Color.FromArgb(244, 246, 248);
        bool inCode = false, hasContent = false, pendingBlank = false;

        box.SuspendLayout();
        try
        {
            box.Clear();
            box.DetectUrls = false;
            using (StringReader reader = new StringReader((body ?? "").Replace("\r\n", "\n").Replace('\r', '\n')))
            {
                string sourceLine;
                while ((sourceLine = reader.ReadLine()) != null)
                {
                    string line = sourceLine.TrimEnd();
                    if (line.TrimStart().StartsWith("```"))
                    {
                        inCode = !inCode;
                        if (!inCode) pendingBlank = hasContent;
                        continue;
                    }
                    if (inCode)
                    {
                        AppendNoteGap(box, normalFont, ref hasContent, ref pendingBlank);
                        AppendNoteFragment(box, line.Length == 0 ? " " : line, codeFont, codeColor, codeBack, 14, 0);
                        AppendNoteBreak(box, normalFont);
                        hasContent = true;
                        continue;
                    }
                    if (String.IsNullOrWhiteSpace(line))
                    {
                        pendingBlank = hasContent;
                        continue;
                    }

                    foreach (string expandedLine in ExpandMergedOrderedItems(line))
                    {
                        string current = expandedLine.TrimEnd();
                        Match heading = Regex.Match(current, @"^\s{0,3}(#{1,6})\s+(.+)$");
                        if (heading.Success)
                        {
                            if (hasContent && !pendingBlank) AppendNoteBreak(box, normalFont);
                            pendingBlank = hasContent;
                            AppendNoteGap(box, normalFont, ref hasContent, ref pendingBlank);
                            int level = heading.Groups[1].Value.Length;
                            Font font = level <= 2 ? titleFont : level == 3 ? headingFont : smallHeadingFont;
                            Color color = level <= 2 ? titleColor : headingColor;
                            AppendInlineNoteMarkup(box, heading.Groups[2].Value.Trim(), font, font, italicFont, codeFont, color);
                            AppendNoteBreak(box, normalFont);
                            hasContent = true;
                            continue;
                        }

                        AppendNoteGap(box, normalFont, ref hasContent, ref pendingBlank);
                        bool quoted = false;
                        Match quote = Regex.Match(current, @"^\s*>\s?(.*)$");
                        if (quote.Success)
                        {
                            quoted = true;
                            current = quote.Groups[1].Value;
                        }

                        Match bullet = Regex.Match(current, @"^(\s*)[-+*]\s+(.+)$");
                        Match ordered = Regex.Match(current, @"^(\s*)(\d{1,3})[.)。]\s*(.*)$");
                        if (bullet.Success)
                        {
                            int level = Math.Min(3, bullet.Groups[1].Value.Length / 2);
                            AppendInlineNoteMarkup(box, (level > 0 ? "–  " : "•  ") + bullet.Groups[2].Value.Trim(),
                                normalFont, boldFont, italicFont, codeFont, normalColor, 18 + level * 18, 16);
                        }
                        else if (ordered.Success)
                        {
                            int level = Math.Min(3, ordered.Groups[1].Value.Length / 2);
                            AppendInlineNoteMarkup(box, ordered.Groups[2].Value + ".  " + ordered.Groups[3].Value.Trim(),
                                normalFont, boldFont, italicFont, codeFont, normalColor, 18 + level * 18, 18);
                        }
                        else
                        {
                            string prefix = quoted ? "▎  " : "";
                            AppendInlineNoteMarkup(box, prefix + current.Trim(), normalFont, boldFont, italicFont, codeFont,
                                quoted ? quoteColor : normalColor, quoted ? 12 : 0, 0);
                        }
                        AppendNoteBreak(box, normalFont);
                        hasContent = true;
                    }
                }
            }
        }
        finally
        {
            box.ResumeLayout();
            box.Select(0, 0);
            box.ScrollToCaret();
            if (box.IsHandleCreated)
            {
                SendMessage(box.Handle, 0x0115, new IntPtr(6), IntPtr.Zero);
                box.BeginInvoke(new Action(delegate
                {
                    if (box.IsDisposed || box.Disposing || !box.IsHandleCreated) return;
                    box.Select(0, 0);
                    box.ScrollToCaret();
                    SendMessage(box.Handle, 0x0115, new IntPtr(6), IntPtr.Zero);
                }));
            }
            boldFont.Dispose();
            italicFont.Dispose();
            titleFont.Dispose();
            headingFont.Dispose();
            smallHeadingFont.Dispose();
            codeFont.Dispose();
        }
    }

    private static void AppendNoteGap(RichTextBox box, Font font, ref bool hasContent, ref bool pendingBlank)
    {
        if (!pendingBlank || !hasContent) { pendingBlank = false; return; }
        AppendNoteFragment(box, "\r\n", font, Color.FromArgb(39, 48, 61), Color.White, 0, 0);
        pendingBlank = false;
    }

    private static void AppendNoteBreak(RichTextBox box, Font font)
    {
        AppendNoteFragment(box, "\r\n", font, Color.FromArgb(39, 48, 61), Color.White, 0, 0);
    }

    private static void AppendInlineNoteMarkup(RichTextBox box, string text, Font normalFont, Font boldFont,
        Font italicFont, Font codeFont, Color color)
    {
        AppendInlineNoteMarkup(box, text, normalFont, boldFont, italicFont, codeFont, color, 0, 0);
    }

    private static void AppendInlineNoteMarkup(RichTextBox box, string text, Font normalFont, Font boldFont,
        Font italicFont, Font codeFont, Color color, int indent, int hangingIndent)
    {
        int position = 0;
        foreach (Match match in NoteInlineMarkup.Matches(text))
        {
            if (match.Index > position)
                AppendNoteFragment(box, CleanUnmatchedNoteMarkup(text.Substring(position, match.Index - position)),
                    normalFont, color, Color.White, indent, hangingIndent);
            string token = match.Value;
            if (token.StartsWith("**") && token.EndsWith("**") && token.Length >= 4)
            {
                AppendNoteFragment(box, token.Substring(2, token.Length - 4), boldFont, color, Color.White, indent, hangingIndent);
            }
            else if (token.StartsWith("`") && token.EndsWith("`") && token.Length >= 2)
            {
                AppendNoteFragment(box, token.Substring(1, token.Length - 2), codeFont, Color.FromArgb(120, 53, 15),
                    Color.FromArgb(244, 246, 248), indent, hangingIndent);
            }
            else if (token.StartsWith("["))
            {
                Match link = Regex.Match(token, @"^\[([^\]]+)\]\(([^\)]+)\)$");
                string label = link.Success ? link.Groups[1].Value : token;
                string url = link.Success ? link.Groups[2].Value : "";
                string display = String.IsNullOrEmpty(url) || url == label ? label : label + "（" + url + "）";
                AppendNoteFragment(box, display, normalFont, color, Color.White, indent, hangingIndent);
            }
            else if (token.StartsWith("*") && token.EndsWith("*") && token.Length >= 2)
            {
                AppendNoteFragment(box, token.Substring(1, token.Length - 2), italicFont, color, Color.White, indent, hangingIndent);
            }
            position = match.Index + match.Length;
        }
        if (position < text.Length)
            AppendNoteFragment(box, CleanUnmatchedNoteMarkup(text.Substring(position)), normalFont, color, Color.White, indent, hangingIndent);
    }

    private static string CleanUnmatchedNoteMarkup(string text)
    {
        return (text ?? "").Replace("**", "").Replace("__", "");
    }

    private static void AppendNoteFragment(RichTextBox box, string text, Font font, Color color, Color backColor,
        int indent, int hangingIndent)
    {
        if (String.IsNullOrEmpty(text)) return;
        box.SelectionStart = box.TextLength;
        box.SelectionLength = 0;
        box.SelectionBullet = false;
        box.SelectionIndent = indent;
        box.SelectionHangingIndent = hangingIndent;
        box.SelectionFont = font;
        box.SelectionColor = color;
        box.SelectionBackColor = backColor;
        box.SelectedText = text;
    }

    private static List<string> ExpandMergedOrderedItems(string line)
    {
        List<string> result = new List<string>();
        Match first = Regex.Match(line, @"^\s*(\d{1,2})[.。]\s*");
        if (!first.Success)
        {
            result.Add(line);
            return result;
        }
        int expected;
        if (!Int32.TryParse(first.Groups[1].Value, out expected))
        {
            result.Add(line);
            return result;
        }
        expected++;
        int segmentStart = 0;
        foreach (Match match in Regex.Matches(line, @"(?:(?<=[。；;!！?？])|\s)\s*(\d{1,2})[。.](?=\s*)"))
        {
            int number;
            if (!Int32.TryParse(match.Groups[1].Value, out number) || number != expected) continue;
            result.Add(line.Substring(segmentStart, match.Index - segmentStart).TrimEnd());
            segmentStart = match.Index;
            while (segmentStart < line.Length && Char.IsWhiteSpace(line[segmentStart])) segmentStart++;
            expected++;
        }
        if (result.Count == 0)
        {
            result.Add(line);
            return result;
        }
        result.Add(line.Substring(segmentStart));
        return result;
    }

    private static string NormalizeOrderedItemsForTest(string line)
    {
        return String.Join("\n", ExpandMergedOrderedItems(line).ToArray());
    }
}
