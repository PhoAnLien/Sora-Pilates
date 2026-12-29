window.soraStudio = {
    downloadBase64File: function (fileName, mimeType, base64Data) {
        const byteCharacters = atob(base64Data);
        const byteNumbers = new Array(byteCharacters.length);
        for (let i = 0; i < byteCharacters.length; i++) {
            byteNumbers[i] = byteCharacters.charCodeAt(i);
        }
        const blob = new Blob([new Uint8Array(byteNumbers)], { type: mimeType });
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = fileName;
        document.body.appendChild(link);
        link.click();
        document.body.removeChild(link);
        URL.revokeObjectURL(url);
    },
    copyText: async function (text) {
        if (navigator.clipboard && window.isSecureContext) {
            await navigator.clipboard.writeText(text);
            return true;
        }
        const ta = document.createElement('textarea');
        ta.value = text;
        ta.style.position = 'fixed';
        ta.style.left = '-9999px';
        document.body.appendChild(ta);
        ta.select();
        document.execCommand('copy');
        document.body.removeChild(ta);
        return true;
    },
    _cmdHelperRef: null,
    _cmdKeyWired: false,
    registerCommandShortcut: function (dotNetRef) {
        this._cmdHelperRef = dotNetRef;
        if (this._cmdKeyWired) return;
        this._cmdKeyWired = true;
        window.addEventListener('keydown', (e) => {
            if ((e.ctrlKey || e.metaKey) && e.key && e.key.toLowerCase() === 'k') {
                e.preventDefault();
                if (this._cmdHelperRef) {
                    this._cmdHelperRef.invokeMethodAsync('ToggleCommandPaletteFromShortcut');
                }
            }
        });
    },
    unregisterCommandShortcut: function () {
        this._cmdHelperRef = null;
    },
    _revealObserver: null,
    _motionWired: false,
    refreshReveals: function () {
        const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        const nodes = document.querySelectorAll('[data-reveal]:not(.is-revealed)');
        if (reduced || !('IntersectionObserver' in window)) {
            nodes.forEach(el => el.classList.add('is-revealed'));
            return;
        }
        if (!this._revealObserver) {
            this._revealObserver = new IntersectionObserver((entries, obs) => {
                entries.forEach(entry => {
                    if (entry.isIntersecting) {
                        entry.target.classList.add('is-revealed');
                        obs.unobserve(entry.target);
                    }
                });
            }, { threshold: 0.08, rootMargin: '0px 0px -24px 0px' });
        }
        const vh = window.innerHeight || 900;
        nodes.forEach(el => {
            const rect = el.getBoundingClientRect();
            if (rect.top < vh * 0.96) {
                el.classList.add('is-revealed');
            } else {
                this._revealObserver.observe(el);
            }
        });
    },
    initMotion: function () {
        const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        if (!reduced) {
            document.documentElement.classList.add('sora-motion-ready');
        }
        this.refreshReveals();
        if (this._motionWired) return;
        this._motionWired = true;

        const onScroll = () => {
            const nav = document.querySelector('.top-navbar');
            if (nav) nav.classList.toggle('is-scrolled', window.scrollY > 18);
            const bar = document.querySelector('.scroll-progress-fill');
            if (bar) {
                const max = Math.max(1, document.documentElement.scrollHeight - window.innerHeight);
                const ratio = Math.min(1, Math.max(0, window.scrollY / max));
                bar.style.transform = `scaleX(${ratio})`;
            }
        };
        window.addEventListener('scroll', onScroll, { passive: true });
        onScroll();

        let rafId = 0;
        const mo = new MutationObserver(() => {
            if (rafId) cancelAnimationFrame(rafId);
            rafId = requestAnimationFrame(() => this.refreshReveals());
        });
        mo.observe(document.body, { childList: true, subtree: true });
    }
};

if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', () => window.soraStudio.initMotion());
} else {
    window.soraStudio.initMotion();
}

