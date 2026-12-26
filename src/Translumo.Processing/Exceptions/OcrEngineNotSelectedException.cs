using System;

namespace Translumo.Processing.Exceptions
{
    public class OcrEngineNotSelectedException : Exception
    {
        public OcrEngineNotSelectedException() : base("No OCR engine is selected")
        {
        }
    }
}
