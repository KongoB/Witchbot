namespace embedserver
{
    public static class MediaSize
    {
        // Discord may refuse to show media declared larger than this on either side.
        private const int MaxSide = 1920;

        /// <summary>
        /// Shrinks the declared size to fit inside 1920 x 1920 and keeps the proportions.
        /// Only the numbers we tell Discord change; the picture or video itself is untouched.
        /// </summary>
        public static (int Width, int Height) Fit(int width, int height)
        {
            if (width <= 0 || height <= 0) return (1280, 720);   // unknown size: use a sensible default

            double scale = Math.Min(1.0, (double)MaxSide / Math.Max(width, height));
            return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
        }
    }
}
