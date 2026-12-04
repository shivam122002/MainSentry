namespace MailSentry.Core.Exceptions;

public class MailSentryException : Exception
{
    public MailSentryException(string message) : base(message)
    {
    }

    public MailSentryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
