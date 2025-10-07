using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Tesseract;

namespace MHWildsChat.Services
{
    public interface IOcrService
    {
        Task<string> RecognizeTextAsync(Bitmap image);
    }

    public class TesseractOcrService : IOcrService
    {
        private readonly string _tessDataPath;

        public TesseractOcrService(string tessDataPath = @"./tessdata")
        {
            _tessDataPath = tessDataPath;
        }

        public async Task<string> RecognizeTextAsync(Bitmap image)
        {
            return await Task.Run(() =>
            {
                try
                {
                    using var engine = new TesseractEngine(_tessDataPath, "eng", EngineMode.Default);
                    
                    // Bitmap‚ðPix‚É•ÏŠ·
                    using var memoryStream = new MemoryStream();
                    image.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
                    memoryStream.Position = 0;
                    
                    using var pix = Pix.LoadFromMemory(memoryStream.ToArray());
                    using var page = engine.Process(pix);
                    return page.GetText();
                }
                catch (Exception ex)
                {
                    return $"OCR Error: {ex.Message}";
                }
            });
        }
    }
}
