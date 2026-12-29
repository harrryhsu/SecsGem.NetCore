using SecsGem.NetCore.Standard;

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

        /// <summary>
        /// ALCD as it is sent: bit 8 while the alarm is set, plus the Code
        /// </summary>
        byte Alcd { get; }
    }

    public interface ICollectionEvent
    {
        SecsId Id { get; }

        string Name { get; }

        bool Enabled { get; }

        IReadOnlyList<SecsId> CollectionReports { get; }

        IReadOnlyList<SecsId> DataVariables { get; }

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

        SecsValue Value { get; }

        GemVariable? Standard { get; }
    }

    public interface IStatusVariable : IVariable
    { }

    public interface IDataVariable : IVariable
    { }

    public interface IEquipmentConstant : IVariable
    {
        SecsValue Min { get; }

        SecsValue Max { get; }

        SecsValue Default { get; }

        /// <summary>
        /// Check a new value the way S2F15 does, for example input of the operator before SetEquipmentConstant
        /// </summary>
        /// <param name="converted">The value converted to the format of the constant</param>
        /// <returns>False if the value does not fit the format or the limits. One element and several can not be swapped.</returns>
        bool IsValid(SecsValue value, out SecsValue converted);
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

        byte ProcessState { get; }

        byte PreviousProcessState { get; }
    }
}
