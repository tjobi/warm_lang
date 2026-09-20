using System.Collections;
using System.Text;

namespace WarmLangUtility.ErrorReporting;

public sealed class ErrorWarrningBag : IEnumerable<ReportedErrorWarning>
{
    private readonly List<ReportedErrorWarning> _reported;

    public ErrorWarrningBag()
    {
        _reported = [];
    }

    public IEnumerator<ReportedErrorWarning> GetEnumerator() => _reported.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _reported.GetEnumerator();

    public void Clear() => _reported.Clear();

    public void Report(string message, bool isError, int line, int col)
    {
        _reported.Add(new ReportedErrorWarning(message, isError, line, col));
    }

    public void Report(string message, bool isError, TextLocation location)
    {
        Report(message, isError, location.StartLine, location.StartColumn);
    }

    public void Report(string message, bool isError, ILocatable locatable)
    {
        Report(message, isError, locatable.Location);
    }

    public bool AnyError() => _reported.Any(r => r.IsError);
}
