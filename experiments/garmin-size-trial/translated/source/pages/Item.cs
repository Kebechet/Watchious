namespace SizeTrial;

public sealed class Item(int id, string name)
{
    public int Id { get; } = id;

    public string Name { get; } = name;

    public bool IsDone { get; set; }
}
