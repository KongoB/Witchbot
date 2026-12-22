namespace embedserver
{
    /// <summary>
    /// Builds the Mastodon-style JSON Discord expects. Most fields are filler that Discord wants to see;
    /// the parameters are the ones that differ per post.
    /// </summary>
    public static class MastodonStatus
    {
        public static object Create(string id, string url, long createdUtc, string content, List<object> media,
                                    string displayName, string username, string accountUrl, string? avatar)
        {
            string createdAt = DateTimeOffset.FromUnixTimeSeconds(createdUtc)
                .UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'");

            return new
            {
                id,
                url,
                uri = url,
                created_at = createdAt,
                edited_at = (string?)null,
                reblog = (object?)null,
                in_reply_to_id = (string?)null,
                in_reply_to_account_id = (string?)null,
                language = "en",
                content,
                spoiler_text = "",
                visibility = "public",
                application = new { name = "Witchbot", website = (string?)null },
                media_attachments = media,
                account = new
                {
                    id,
                    display_name = displayName,
                    username,
                    acct = username,
                    url = accountUrl,
                    uri = accountUrl,
                    created_at = createdAt,
                    locked = false,
                    bot = false,
                    discoverable = true,
                    indexable = false,
                    group = false,
                    avatar,
                    avatar_static = avatar,
                    header = "",
                    header_static = "",
                    followers_count = 0,
                    following_count = 0,
                    statuses_count = 0,
                    hide_collections = false,
                    noindex = false,
                    emojis = Array.Empty<object>(),
                    roles = Array.Empty<object>(),
                    fields = Array.Empty<object>()
                },
                mentions = Array.Empty<object>(),
                tags = Array.Empty<object>(),
                emojis = Array.Empty<object>(),
                card = (object?)null,
                poll = (object?)null
            };
        }

        /// <summary>One picture or video under the text. "type" is "image" or "video".</summary>
        public static object Attachment(string id, string type, string url, string? previewUrl, int width, int height)
        {
            (width, height) = MediaSize.Fit(width, height);

            return new
            {
                id,
                type,
                url,
                preview_url = previewUrl,
                remote_url = (string?)null,
                preview_remote_url = (string?)null,
                text_url = (string?)null,
                description = (string?)null,
                meta = new
                {
                    original = new
                    {
                        width,
                        height,
                        size = $"{width}x{height}",
                        aspect = (double)width / height
                    }
                }
            };
        }
    }
}
