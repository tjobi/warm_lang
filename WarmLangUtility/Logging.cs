namespace WarmLangUtility;

public interface ILogger
{
    void Log(string message);
    void Log(object? message);
    void Debug(string message);
    void Debug(object? message);
    void LogWarning(string message);
    void LogError(string message);
    void LogError(object? obj);
}

public class ConsoleLogger(bool debug = false) : ILogger
{
    public void Log(object? obj) => Console.WriteLine(obj);
    public void Log(string message) => Console.WriteLine(message);
    public void LogWarning(string message) 
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        // Console.Write("[WARNING] ");
        Console.WriteLine(message);
        Console.ResetColor();
    }
    public void LogWarning(object? message) 
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        // Console.Write("[WARNING] ");
        Console.WriteLine(message);
        Console.ResetColor();
    }
    public void LogError(string message) {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.Write("[ERROR] ");
        Console.WriteLine(message);
        Console.ResetColor();
    }
    public void LogError(object? obj)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        // Console.Write($"[ERROR] ");
        Console.WriteLine(obj);
        Console.ResetColor();
    }

    public void Debug(string message)
    {
        if (debug)
            Console.WriteLine($"[DEBUG] {message}");
    }
    public void Debug(object? obj)
    {
        if (debug)
        {
            Console.Write("[DEBUG] ");
            Console.WriteLine(obj);
        }
    } 
}