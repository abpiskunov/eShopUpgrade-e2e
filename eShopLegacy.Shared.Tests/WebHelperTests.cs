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
    }
}
