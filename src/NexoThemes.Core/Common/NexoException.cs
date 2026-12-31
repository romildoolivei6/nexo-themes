namespace NexoThemes.Core.Common;

/// <summary>Erro previsto, com mensagem pronta para ser exibida ao usuário.</summary>
public class NexoException : Exception
{
    public NexoException(string message) : base(message) { }
    public NexoException(string message, Exception inner) : base(message, inner) { }
}
