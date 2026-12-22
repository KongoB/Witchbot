using System.Text.Json.Serialization;

namespace embedserver
{
    public class FxTwitterResponse
    {
        [JsonPropertyName("tweet")]
        public Tweet? Tweet { get; set; }
    }
    public class Tweet
    {
        [JsonPropertyName("url")]
        public string? Url {get; set; }

        [JsonPropertyName("text")]
        public string? Text {get; set; }

        [JsonPropertyName("author")]
        public Author? Author {get; set; }

        [JsonPropertyName("media")]
        public Media? Media {get; set; }

        [JsonPropertyName("replies")]
        public int Replies { get; set; }

        [JsonPropertyName("retweets")]
        public int Retweets { get; set; }

        [JsonPropertyName("likes")]
        public int Likes { get; set; }

        [JsonPropertyName("views")]
        public int Views { get; set; }
        [JsonPropertyName("created_timestamp")]
        public long CreatedTimestamp { get; set; }
        [JsonPropertyName("quote")]
        public Tweet? Quote { get; set; }

        // Only filled in when we asked for a language, and the tweet isn't in that language already.
        [JsonPropertyName("translation")]
        public Translation? Translation { get; set; }
    }

    public class Translation
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }

        [JsonPropertyName("source_lang")]
        public string? SourceLanguage { get; set; }           // "ja"

        [JsonPropertyName("source_lang_en")]
        public string? SourceLanguageName { get; set; }       // "Japanese"
    }

    public class Author
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("screen_name")]
        public string? ScreenName { get; set; }

        [JsonPropertyName("avatar_url")]
        public string? AvatarUrl { get; set; }
    }

    public class Media
    {
        [JsonPropertyName("videos")]
        public List<Video>? Videos { get; set; }

        // Every photo, video and gif of the tweet, in the order they were posted.
        // Photos have the same fields as videos, just without formats and a thumbnail.
        [JsonPropertyName("all")]
        public List<Video>? All { get; set; }
    }

    public class Video
    {
        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("thumbnail_url")]
        public string? ThumbnailUrl { get; set; }

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }

        [JsonPropertyName("formats")]
        public List<VideoFormat>? Formats { get; set; }
        [JsonPropertyName("type")]
        public string? Type { get; set; }
    }

    public class VideoFormat
    {
        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("bitrate")]
        public int Bitrate { get; set; }

        [JsonPropertyName("container")]
        public string? Container { get; set; }
    }
}