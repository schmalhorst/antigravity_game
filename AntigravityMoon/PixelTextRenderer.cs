using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace AntigravityMoon
{
    public static class PixelTextRenderer
    {
        public static SpriteFont Font { get; set; }

        public static void Init()
        {
            // Initialization handled via Content.Load in Game1.cs
        }

        private static string SanitizeForFont(string text)
        {
            if (string.IsNullOrEmpty(text) || Font == null) return "";
            string upper = text.ToUpper();
            bool needsClean = false;
            for (int i = 0; i < upper.Length; i++)
            {
                char c = upper[i];
                if (c != '\n' && c != '\r' && !Font.Characters.Contains(c))
                {
                    needsClean = true;
                    break;
                }
            }
            if (!needsClean) return upper;

            var sb = new StringBuilder(upper.Length);
            for (int i = 0; i < upper.Length; i++)
            {
                char c = upper[i];
                if (c == '\n' || c == '\r' || Font.Characters.Contains(c))
                {
                    sb.Append(c);
                }
                else if (c == '\u2014' || c == '\u2013') // em-dash / en-dash
                {
                    sb.Append('-');
                }
                else if (c == '\u2018' || c == '\u2019') // curly single quotes
                {
                    sb.Append('\'');
                }
                else if (c == '\u201C' || c == '\u201D') // curly double quotes
                {
                    sb.Append('"');
                }
                else
                {
                    sb.Append(' ');
                }
            }
            return sb.ToString();
        }

        public static void DrawText(SpriteBatch spriteBatch, Texture2D texture, string text, Vector2 position, Color color, float scale = 1f)
        {
            if (Font != null && !string.IsNullOrEmpty(text))
            {
                // Adjust scale downward because SpriteFont's baseline 24pt size is much taller than the original 3x5 pixel map. 
                // Increased multiplier from 0.2x to 0.45x because VT323 renders visually smaller than standard fonts at the same point-size.
                float actualScale = scale * 0.45f;
                // Add uppercase conversion & safe font glyph sanitization so SpriteFont never crashes on non-ASCII chars
                string safeText = SanitizeForFont(text);
                spriteBatch.DrawString(Font, safeText, position, color, 0f, Vector2.Zero, actualScale, SpriteEffects.None, 0f);
            }
        }
    }
}
