namespace StrengthPlanner.Application.Exceptions;

public class MesocycleGenerationException : Exception
{
    public MesocycleGenerationException(string message) : base(message)
    {
    }

    /// <summary>
    /// For a generation that failed because of a fault, not because of what was asked: the inner
    /// exception keeps it in the error log.
    /// </summary>
    public MesocycleGenerationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
