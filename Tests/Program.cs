using SleekMail;

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
static void Throws<T>(Action action) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new Exception("Expected " + typeof(T).Name);
}

Assert(MailInput.ParseRecipients("").Count == 0, "Empty Cc");
Assert(MailInput.ParseRecipients("alice@example.com; bob@example.org").Count == 2, "Semicolon-separated addresses");
Assert(MailInput.ParseRecipients("\"Doe, Jane\" <jane@example.com>, bob@example.org").Count == 2, "Quoted names");
Throws<FormatException>(() => MailInput.ParseRecipients("alice@example.com; invalid"));
Throws<FileNotFoundException>(() => MailInput.RequireAttachments(new[] { Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()) }).ToArray());
Assert(MailInput.IsRiskyAttachment("file.EXE"), "Executable warning");
Assert(!MailInput.IsRiskyAttachment("report.pdf"), "PDF is not an executable extension");
Console.WriteLine("SleekMail smoke checks passed.");
