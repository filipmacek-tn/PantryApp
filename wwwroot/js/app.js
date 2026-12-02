(function () {
    const splash = document.getElementById('app-splash');

    function hideSplash() {
        if (!splash || splash.classList.contains('hide')) return;
        splash.classList.add('hide');
        window.setTimeout(() => splash.remove(), 450);
    }

    // Hide immediately if shell is already rendered (e.g. after navigation)
    if (splash) {
        if (document.querySelector('.app-shell, .auth-shell')) {
            hideSplash();
        } else {
            const observer = new MutationObserver(() => {
                if (document.querySelector('.app-shell, .auth-shell')) {
                    observer.disconnect();
                    hideSplash();
                }
            });
            observer.observe(document.body, { childList: true, subtree: true });

            // Safety net if the circuit takes longer than expected.
            window.setTimeout(hideSplash, 8000);
        }

        // Also hide on enhancedload (Blazor navigation)
        if (window.Blazor) {
            Blazor.addEventListener('enhancedload', () => {
                hideSplash();
                window.scrollTo({ top: 0, behavior: 'instant' });
            });
        }
    }

    // Ensure scroll to top on any navigation
    if (window.Blazor) {
        Blazor.addEventListener('enhancedload', () => {
            window.scrollTo({ top: 0, behavior: 'instant' });
        });
    }

    // Listen for circuit reconnection events
    if (window.Blazor) {
        Blazor.addEventListener('circuitconnected', () => {
            hideSplash();
            console.debug('[PantryWeb] Circuit connected');
        });

        Blazor.addEventListener('circuitdisconnected', () => {
            console.debug('[PantryWeb] Circuit disconnected');
        });
    }
})();
