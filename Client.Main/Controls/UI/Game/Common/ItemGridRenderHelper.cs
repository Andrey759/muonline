using System;
using Client.Main.Content;
using Client.Main.Controllers;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Common
{
    public static class ItemGridRenderHelper
    {
        public static Point GetSlotAtScreenPosition(Rectangle displayRect, Rectangle gridRect, int columns, int rows, int squareWidth, int squareHeight, Point screenPos)
        {
            Point gridOrigin = new(displayRect.X + gridRect.X, displayRect.Y + gridRect.Y);
            int localX = screenPos.X - gridOrigin.X;
            int localY = screenPos.Y - gridOrigin.Y;

            if (localX < 0 || localY < 0) return new Point(-1, -1);

            int slotX = localX / squareWidth;
            int slotY = localY / squareHeight;

            if (slotX < 0 || slotX >= columns || slotY < 0 || slotY >= rows)
                return new Point(-1, -1);

            return new Point(slotX, slotY);
        }

        public static void DrawGridOverlays(
            SpriteBatch spriteBatch,
            Texture2D pixel,
            Rectangle displayRect,
            Rectangle gridRect,
            InventoryItem hoveredItem,
            Point hoveredSlot,
            int squareWidth,
            int squareHeight,
            Color slotHover,
            Color accent,
            float alpha)
        {
            if (pixel == null) return;

            Point gridOrigin = new(displayRect.X + gridRect.X, displayRect.Y + gridRect.Y);

            if (hoveredSlot.X >= 0)
            {
                var rect = new Rectangle(
                    gridOrigin.X + hoveredSlot.X * squareWidth,
                    gridOrigin.Y + hoveredSlot.Y * squareHeight,
                    squareWidth, squareHeight);
                spriteBatch.Draw(pixel, rect, slotHover * alpha);
            }

            if (hoveredItem != null)
            {
                for (int y = 0; y < hoveredItem.Definition.Height; y++)
                {
                    for (int x = 0; x < hoveredItem.Definition.Width; x++)
                    {
                        int sx = hoveredItem.GridPosition.X + x;
                        int sy = hoveredItem.GridPosition.Y + y;

                        if (sx == hoveredSlot.X && sy == hoveredSlot.Y)
                            continue;

                        var rect = new Rectangle(
                            gridOrigin.X + sx * squareWidth,
                            gridOrigin.Y + sy * squareHeight,
                            squareWidth, squareHeight);
                        spriteBatch.Draw(pixel, rect, accent * 0.25f * alpha);
                    }
                }
            }
        }

        public static void DrawItemStackCount(SpriteBatch spriteBatch, SpriteFont font, Rectangle rect, int quantity, Color textColor, float alpha)
        {
            if (font == null) return;
            string text = quantity.ToString();
            SpriteFont renderFont = GraphicsManager.GetUiFont(10f, out float scale) ?? font;
            Vector2 size = renderFont.MeasureString(text) * scale;
            Vector2 pos = new(
                MathF.Round(rect.Right - size.X - 3),
                MathF.Round(rect.Y + 2));

            Texture2D pixel = GraphicsManager.Instance.Pixel;
            if (pixel != null)
            {
                var background = new Rectangle(
                    (int)pos.X - 2,
                    (int)pos.Y - 1,
                    (int)MathF.Ceiling(size.X) + 4,
                    (int)MathF.Ceiling(size.Y) + 2);
                spriteBatch.Draw(pixel, background, Color.Black * 0.72f * alpha);
            }

            spriteBatch.DrawString(renderFont, text, pos + Vector2.One, Color.Black * 0.8f * alpha,
                                   0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            spriteBatch.DrawString(renderFont, text, pos, textColor * alpha,
                                   0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        /// <summary>
        /// Stackable items (potions, ammo) show their count in the corner; their level stays in the tooltip. Packed
        /// jewels always show their level: most of them take the zero durability of their single jewel (group 14, like
        /// potions), so they looked stackable and a pack of 10 Bless or Soul had no badge.
        /// </summary>
        public static bool ShowsLevelBadge(InventoryItem item) =>
            item?.Definition != null && DisplayLevel(item) > 0 &&
            (ItemDatabase.IsPackedJewel(item.Definition.Group, item.Definition.Id) ||
             !(item.Definition.BaseDurability == 0 && item.Definition.MagicDurability == 0));

        /// <summary>Level to show for the item: packed jewels of 10/20/30 are +1/+2/+3.</summary>
        public static int DisplayLevel(InventoryItem item) =>
            item?.Definition == null
                ? item?.Details.Level ?? 0
                : ItemDatabase.GetDisplayLevel(item.Definition.Group, item.Definition.Id, item.Details.Level);

        /// <summary>Level badge colour like the item name: excellent green, ancient blue, +7 and higher gold.</summary>
        public static Color LevelBadgeColor(InventoryItem item)
        {
            if (item == null) return new Color(200, 200, 200);
            if (item.Details.IsExcellent) return new Color(110, 230, 110);
            if (item.Details.IsAncient) return new Color(90, 190, 255);
            return item.Details.Level >= 7 ? new Color(255, 205, 80)
                : item.Details.Level >= 4 ? new Color(225, 210, 160)
                : new Color(200, 200, 200);
        }

        public static void DrawItemLevelBadge(SpriteBatch spriteBatch, Texture2D pixel, SpriteFont font, Rectangle rect, int level, Func<int, Color> levelColorSelector, Color shadowColor)
        {
            if (font == null || level <= 0 || pixel == null) return;

            string text = $"+{level}";
            SpriteFont renderFont = GraphicsManager.GetUiFont(9f, out float scale) ?? font;

            Vector2 textSize = renderFont.MeasureString(text) * scale;
            Vector2 pos = new(
                rect.X + 2,
                MathF.Round(rect.Bottom - textSize.Y - 2));

            Color levelColor = levelColorSelector(level);

            var bgRect = new Rectangle((int)pos.X - 2, (int)pos.Y - 1, (int)textSize.X + 4, (int)textSize.Y + 2);
            spriteBatch.Draw(pixel, bgRect, shadowColor);

            spriteBatch.DrawString(renderFont, text, pos + Vector2.One, Color.Black * 0.8f, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            spriteBatch.DrawString(renderFont, text, pos, levelColor, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        public static void DrawItemPlaceholder(SpriteBatch spriteBatch, Texture2D pixel, SpriteFont font, Rectangle rect, InventoryItem item, Color bgColor, Color textColor)
        {
            if (pixel == null) return;

            spriteBatch.Draw(pixel, rect, bgColor);

            if (font != null && item.Definition.Name != null)
            {
                string shortName = item.Definition.Name.Length > 5
                    ? item.Definition.Name[..5] + ".."
                    : item.Definition.Name;

                SpriteFont renderFont = GraphicsManager.GetUiFont(8f, out float scale) ?? font;
                Vector2 size = renderFont.MeasureString(shortName) * scale;
                Vector2 pos = new(rect.X + (rect.Width - size.X) / 2, rect.Y + (rect.Height - size.Y) / 2);

                spriteBatch.DrawString(renderFont, shortName, pos, textColor,
                                       0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
        }
    }
}
