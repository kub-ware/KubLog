using System.Text;

namespace KubLog;

public sealed class LogViewport
{
    private SyslogEntry[] entries = [];
    private int pageSize = 1, maxHorizontal;
    public int SelectedIndex { get; private set; } = -1;
    public int FirstRow { get; private set; }
    public int HorizontalOffset { get; private set; }
    public bool Following { get; private set; } = true;

    public void Update(SyslogEntry[] current, int rows, int columns)
    {
        var selected = SelectedIndex >= 0 && SelectedIndex < entries.Length ? entries[SelectedIndex] : null;
        var previousIndex = SelectedIndex;
        entries = current;
        pageSize = Math.Max(1, rows);
        var preservedIndex = selected is null ? -1 : Array.FindIndex(entries, entry => ReferenceEquals(entry, selected));
        if (Following) SelectedIndex = entries.Length - 1;
        else if (preservedIndex >= 0)
        {
            SelectedIndex = preservedIndex;
            FirstRow += preservedIndex - previousIndex;
        }
        else SelectedIndex = entries.Length == 0 ? -1 : Math.Clamp(previousIndex, 0, entries.Length - 1);
        maxHorizontal = Math.Max(0, entries.Select(e => Syslog.Line(e).EnumerateRunes().Count()).DefaultIfEmpty(0).Max() - Math.Max(1, columns));
        HorizontalOffset = Math.Min(HorizontalOffset, maxHorizontal);
        KeepVisible();
    }

    public void Move(int lines)
    {
        if (entries.Length == 0) return;
        SelectedIndex = Math.Clamp(SelectedIndex + lines, 0, entries.Length - 1);
        Following = SelectedIndex == entries.Length - 1;
        KeepVisible();
    }

    public void Page(int direction)
    {
        if (entries.Length == 0) return;
        FirstRow += direction * pageSize;
        Move(direction * pageSize);
    }

    public void ScrollHorizontal(int columns) => HorizontalOffset = Math.Clamp(HorizontalOffset + columns, 0, maxHorizontal);

    public void JumpToStart()
    {
        SelectedIndex = entries.Length == 0 ? -1 : 0;
        FirstRow = 0;
        Following = false;
    }

    public void JumpToEnd()
    {
        SelectedIndex = entries.Length - 1;
        Following = true;
        KeepVisible();
    }

    public void Reset()
    {
        Following = true;
        HorizontalOffset = 0;
    }

    private void KeepVisible()
    {
        FirstRow = Math.Clamp(FirstRow, 0, Math.Max(0, entries.Length - pageSize));
        if (SelectedIndex < FirstRow) FirstRow = Math.Max(0, SelectedIndex);
        if (SelectedIndex >= FirstRow + pageSize) FirstRow = SelectedIndex - pageSize + 1;
    }
}
