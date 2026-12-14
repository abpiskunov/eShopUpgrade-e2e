using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace eShopLegacy.Utilities
{
    public class Serializing
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            PropertyNamingPolicy = null,
            WriteIndented = false
        };

        public Stream SerializeJson<T>(T input)
        {
            var stream = new MemoryStream();
            SerializeJson(input, stream);
            return stream;
        }

        public void SerializeJson<T>(T input, Stream destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            JsonSerializer.Serialize(destination, input, JsonOptions);
            if (destination.CanSeek)
            {
                destination.Seek(0, SeekOrigin.Begin);
            }
        }

        public T DeserializeJson<T>(Stream stream)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (stream.CanSeek)
            {
                stream.Seek(0, SeekOrigin.Begin);
            }

            var result = JsonSerializer.Deserialize<T>(stream, JsonOptions);
            if (result == null)
            {
                throw new JsonException("Deserialized value was null.");
            }

            return result;
        }
    }
}
