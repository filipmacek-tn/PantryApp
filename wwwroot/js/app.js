(function () {
    const splash = document.getElementById('app-splash');

    function hideSplash() {
        if (!splash || splash.classList.contains('hide')) return;
        splash.classList.add('hide');
        window.setTimeout(() => splash.remove(), 450);
    }

    if (splash) {
        const observer = new MutationObserver(() => {
            if (document.querySelector('.app-shell, .auth-shell')) {
                observer.disconnect();
                hideSplash();
            }
        });
        observer.observe(document.body, { childList: true, subtree: true });

        // Safety net if the circuit takes longer than expected.
        window.setTimeout(hideSplash, 10000);
    }

    // Make the mobile browser chrome feel more app-like after navigation.
    Blazor.addEventListener('enhancedload', () => {
        window.scrollTo({ top: 0, behavior: 'instant' });
    });
})();
