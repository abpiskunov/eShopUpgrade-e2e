using eShopLegacy.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace eShopLegacy.Shared.Tests
{
    [TestClass]
    public class WebHelperTests
    {
        [TestCleanup]
        public void Cleanup()
        {
            WebHelper.SetCurrentRequestUserAgent(null);
        }

        [TestMethod]
        public void UserAgent_Throws_WhenNoAccessorConfigured()
        {
            WebHelper.SetCurrentRequestUserAgent(null);
            Assert.ThrowsException<InvalidOperationException>(() =>
            {
                _ = WebHelper.UserAgent;
            });
        }

        [TestMethod]
        public void UserAgent_UsesRequestValue_WhenProvided()
        {
            WebHelper.SetCurrentRequestUserAgent("UA-Shared-Tests");
            Assert.AreEqual("UA-Shared-Tests", WebHelper.UserAgent);
        }
    }
}
