using System;

namespace eShopLegacyMVC.Diagnostics;

public interface IRequestExceptionRecorder
{
    void Record(string requestId, Exception exception);
}
