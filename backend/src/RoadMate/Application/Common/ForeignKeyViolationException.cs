namespace RoadMate.Application.Common;

public class ForeignKeyViolationException(Exception? innerException = null) : Exception("Vi phạm khoá ngoại.", innerException);
