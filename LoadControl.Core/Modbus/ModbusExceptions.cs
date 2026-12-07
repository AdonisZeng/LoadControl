namespace LoadControl.Core.Modbus;

/// <summary>
/// Modbus 通信异常的基类。
/// </summary>
public class ModbusException : Exception
{
    /// <summary>
    /// 使用错误描述构造异常。
    /// </summary>
    public ModbusException(string message) : base(message)
    {
    }

    /// <summary>
    /// 使用错误描述与内部异常构造异常。
    /// </summary>
    public ModbusException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>
/// 等待从站应答超时，通常意味着接线错误、地址不匹配或设备未上电。
/// </summary>
public sealed class ModbusTimeoutException : ModbusException
{
    /// <summary>
    /// 使用错误描述构造异常。
    /// </summary>
    public ModbusTimeoutException(string message) : base(message)
    {
    }

    /// <summary>
    /// 使用错误描述与内部异常构造异常。
    /// </summary>
    public ModbusTimeoutException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>
/// 应答帧格式非法、CRC 不匹配或从站地址不符。
/// </summary>
public sealed class ModbusFrameException : ModbusException
{
    /// <summary>
    /// 使用错误描述构造异常。
    /// </summary>
    public ModbusFrameException(string message) : base(message)
    {
    }

    /// <summary>
    /// 使用错误描述与内部异常构造异常。
    /// </summary>
    public ModbusFrameException(string message, Exception innerException) : base(message, innerException)
    {
    }
}

/// <summary>
/// 从站返回了异常功能码（0x80 | 原功能码）。
/// </summary>
public sealed class ModbusExceptionResponseException : ModbusException
{
    /// <summary>
    /// 使用从站返回的异常信息构造异常。
    /// </summary>
    /// <param name="functionCode">被拒绝的功能码。</param>
    /// <param name="exceptionCode">从站返回的异常码。</param>
    public ModbusExceptionResponseException(byte functionCode, byte exceptionCode)
        : base($"从站拒绝请求（功能码 0x{functionCode:X2}，异常码 0x{exceptionCode:X2}）。")
    {
        FunctionCode = functionCode;
        ExceptionCode = exceptionCode;
    }

    /// <summary>
    /// 被拒绝的功能码。
    /// </summary>
    public byte FunctionCode { get; }

    /// <summary>
    /// 从站返回的异常码。
    /// </summary>
    public byte ExceptionCode { get; }
}
