using SecsGem.NetCore.Enum;

// What SecsGemServer.Feature shows, see the classes with the same name for the meaning. Only FeatureStore.Edit can change something.
namespace SecsGem.NetCore.Feature.Server
{
    public interface IAlarm
    {
        SecsId Id { get; }

        string Description { get; }

        bool Enabled { get; }

        bool Active { get; }

        byte Code { get; }

        SecsId SetEventId { get; }

        SecsId ClearEventId { get; }
    }

    public interface ICollectionEvent
    {
        SecsId Id { get; }

        string Name { get; }

        bool Enabled { get; }

        IReadOnlyList<ICollectionReport> CollectionReports { get; }

        GemEvent? Standard { get; }
    }

    public interface ICollectionReport
    {
        SecsId Id { get; }

        IReadOnlyList<IVariable> Variables { get; }
    }

    public interface ICommand
    {
        string Name { get; }

        string Description { get; }
    }

    public interface IVariable
    {
        SecsId Id { get; }

        string Name { get; }

        string Unit { get; }

        object Value { get; }

        GemVariable? Standard { get; }
    }

    public interface IStatusVariable : IVariable
    { }

    public interface IDataVariable : IVariable
    { }

    public interface IEquipmentConstant : IVariable
    {
        object Min { get; }

        object Max { get; }

        object Default { get; }
    }

    public interface IProcessProgram
    {
        string Id { get; }

        IReadOnlyList<byte> Body { get; }
    }

    public interface ITerminal
    {
        uint Id { get; }

        string Name { get; }
    }

    public interface IGemServerDevice
    {
        string Model { get; }

        string Revision { get; }
    }
}
