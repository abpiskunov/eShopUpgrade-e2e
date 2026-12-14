using eShopLegacy.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class WebHelperTests
    {
        [TestMethod]
        public void ResolveUserAgent_PrefersProvidedValue()
        {
            Assert.AreEqual("UA-Shared-Tests", WebHelper.ResolveUserAgent("UA-Shared-Tests"));
        }

#if NETFRAMEWORK
        [TestMethod]
        public void UserAgent_ReadsHttpContextValue()
        {
            using var handle = WebHelperTestHooks.OverrideFrameworkUserAgent(() => "Framework-UA");
            Assert.AreEqual("Framework-UA", WebHelper.UserAgent);
        }

        [TestMethod]
        public void ResolveUserAgent_FallsBackToHttpContext()
        {
            using var handle = WebHelperTestHooks.OverrideFrameworkUserAgent(() => "Framework-UA");
            Assert.AreEqual("Framework-UA", WebHelper.ResolveUserAgent(null));
        }
#else
        [TestMethod]
        public void UserAgent_ThrowsOutsideSystemWeb()
        {
            Assert.ThrowsException<InvalidOperationException>(() => _ = WebHelper.UserAgent);
        }

        [TestMethod]
        public void ResolveUserAgent_RequiresValueOutsideSystemWeb()
        {
            Assert.ThrowsException<InvalidOperationException>(() => WebHelper.ResolveUserAgent(null));
        }
#endif
    }
}
