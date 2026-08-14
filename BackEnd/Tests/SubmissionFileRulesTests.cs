using LanguageInstitute.Application.Features.Assignments;
using Xunit;

namespace LanguageInstitute.Tests;

public class SubmissionFileRulesTests
{
    [Fact]
    public void P039_Accepts_plain_text()
    {
        Assert.Null(SubmissionFileRules.Validate("notes.txt", "text/plain", 12));
    }

    [Fact]
    public void P039_Accepts_pdf_octet_stream_fallback()
    {
        Assert.Null(SubmissionFileRules.Validate("essay.pdf", "application/octet-stream", 2048));
    }

    [Fact]
    public void P039_Rejects_empty_file()
    {
        var error = SubmissionFileRules.Validate("notes.txt", "text/plain", 0);
        Assert.Contains("empty", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void P039_Rejects_oversize()
    {
        var error = SubmissionFileRules.Validate(
            "notes.txt", "text/plain", SubmissionFileRules.MaxBytes + 1);
        Assert.Contains("too large", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void P039_Rejects_exe_extension()
    {
        var error = SubmissionFileRules.Validate("payload.exe", "application/octet-stream", 100);
        Assert.Contains("not allowed", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void P039_Rejects_disallowed_mime()
    {
        var error = SubmissionFileRules.Validate("notes.txt", "application/x-msdownload", 100);
        Assert.Contains("not allowed", error, StringComparison.OrdinalIgnoreCase);
    }
}
