

namespace MtgDeckBuilderServices
{
    public class BulkWorkerException : Exception
    {
        public int LastProcessedIndex { get; }
        public BulkWorkerException(string message, int lastProcessedIndex, Exception inner = null)
            : base(message, inner) => LastProcessedIndex = lastProcessedIndex;
    }
}