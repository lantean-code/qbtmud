using AwesomeAssertions;

namespace Lantean.QBTMud.Test.JavaScript
{
    public sealed class TabVisibilityInteropTests
    {
        [Fact]
        public async Task GIVEN_VisibilitySubscription_WHEN_TabVisibilityChanges_THEN_NotifiesOnlyWhileVisibleAndSubscribed()
        {
            await using var target = await JavaScriptTestPage.CreateAsync("interop.js");

            var callbacks = await target.Page.EvaluateAsync<string[]>("""
                () => {
                    const callbacks = [];
                    const changeVisibility = state => {
                        Object.defineProperty(document, "visibilityState", { configurable: true, value: state });
                        document.dispatchEvent(new Event("visibilitychange"));
                    };
                    const subscription = qbt.subscribeTabVisible({
                        invokeMethodAsync: async method => callbacks.push(method)
                    });
                    changeVisibility("hidden");
                    changeVisibility("visible");
                    qbt.unsubscribeTabVisible(subscription);
                    changeVisibility("visible");
                    return callbacks;
                }
                """);

            callbacks.Should().Equal("OnTabVisible");
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GIVEN_CallbackRejects_WHEN_VisibilityChanges_THEN_LogsFailureOnlyForActiveSubscription(bool stillSubscribed)
        {
            await using var target = await JavaScriptTestPage.CreateAsync("interop.js");

            var loggedErrors = await target.Page.EvaluateAsync<int>("""
                async stillSubscribed => {
                    let loggedErrors = 0;
                    const originalError = console.error;
                    console.error = () => loggedErrors++;
                    try {
                        const subscription = qbt.subscribeTabVisible({
                            invokeMethodAsync: () => Promise.reject(new Error("Callback failed"))
                        });
                        Object.defineProperty(document, "visibilityState", { configurable: true, value: "visible" });
                        document.dispatchEvent(new Event("visibilitychange"));
                        if (!stillSubscribed) {
                            qbt.unsubscribeTabVisible(subscription);
                        }
                        await Promise.resolve();
                        return loggedErrors;
                    } finally {
                        console.error = originalError;
                    }
                }
                """, stillSubscribed);

            loggedErrors.Should().Be(stillSubscribed ? 1 : 0);
        }
    }
}
