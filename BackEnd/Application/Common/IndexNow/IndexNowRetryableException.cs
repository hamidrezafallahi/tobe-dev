namespace LanguageInstitute.Application.Common.IndexNow;

public sealed class IndexNowRetryableException : Exception
{
    public IndexNowRetryableException(string message, Exception? inner = null) : base(message, inner) { }
}
