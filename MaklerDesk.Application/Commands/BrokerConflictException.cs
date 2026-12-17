namespace MaklerDesk.Application.Commands;
public sealed class BrokerConflictException(string message) : InvalidOperationException(message);
public sealed class RecordNotFoundException(string message) : InvalidOperationException(message);
