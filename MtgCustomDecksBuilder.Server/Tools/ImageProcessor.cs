using Microsoft.Extensions.Caching.Memory;
using Persistence.Schema;
using System.Text.RegularExpressions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Formats.Png;
using BObj.Dto;

namespace MtgCustomDecksBuilder.Server.Tools
{
    public class ImageProcessor
    {
        private readonly IMemoryCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;

        public ImageProcessor(IMemoryCache cache, IHttpClientFactory httpClientFactory)
        {
            _cache = cache;
            _httpClientFactory = httpClientFactory;
        }

        public void ProcessImages()
        {
            var mtgCards = _cache.Get<List<MtgCardDto>>("MtgCardDtosCache");
            if (mtgCards != null)
            {
                Task.Run(() => ProcessImagesAsync(mtgCards));
            }
        }

        public async Task ProcessImagesAsync(List<MtgCardDto> mtgCards)
        {
            foreach (var card in mtgCards)
            {
                string imageUrl = card.ImageUrl;
                if (!string.IsNullOrEmpty(imageUrl) && !string.IsNullOrEmpty(ExtractMultiverseId(imageUrl)))
                {
                    await ProcessAndSaveImageAsync(imageUrl, ExtractMultiverseId(imageUrl).ToString());
                }
            }
        }

        public string ExtractMultiverseId(string imageUrl)
        {
            var match = Regex.Match(imageUrl, @"multiverseid=(\d+)");
            return match.Success ? match.Groups[1].Value : string.Empty;
        }

        private async Task ProcessAndSaveImageAsync(string imageUrl, string cardId)
        {
            string savePath = $@"C:\temp\downloadedImage\mv_{cardId}.png";

            if (File.Exists(savePath))
            {
                return;
            }

            using (HttpClient client = _httpClientFactory.CreateClient())
            {
                byte[] imageBytes = await client.GetByteArrayAsync(imageUrl);

                using (var ms = new MemoryStream(imageBytes))
                using (var image = await Image.LoadAsync<Rgba32>(ms))
                {
                    image.Mutate(x => x.Resize(745, 1040));
                    int newWidth = 815;
                    int newHeight = 1110;

                    using (var outputImage = new Image<Rgba32>(newWidth, newHeight, new Rgba32(0, 0, 0, 255)))
                    {
                        int x = (newWidth - image.Width) / 2;
                        int y = (newHeight - image.Height) / 2;
                        outputImage.Mutate(ctx => ctx.DrawImage(image, new Point(x, y), 1f));

                        Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                        await outputImage.SaveAsync(savePath, new PngEncoder());
                    }
                }
            }
        }
    }
}
