(function () {
    document.querySelectorAll('[data-copy]').forEach(btn => {
        btn.addEventListener('click', async () => {
            const text = btn.getAttribute('data-copy');
            if (!text || !navigator.clipboard) return;
            try {
                await navigator.clipboard.writeText(text);
                const orig = btn.textContent;
                btn.textContent = 'Đã sao chép';
                btn.classList.add('btn-success');
                setTimeout(() => {
                    btn.textContent = orig;
                    btn.classList.remove('btn-success');
                }, 1500);
            } catch { /* ignore */ }
        });
    });
    window.initTaxLookup = function (opts) {
        const taxInput = document.getElementById(opts.taxInputId);
        const nameInput = document.getElementById(opts.nameInputId);
        const addrInput = document.getElementById(opts.addrInputId);
        const btn = document.getElementById(opts.buttonId);
        const statusEl = document.getElementById(opts.statusId);
        if (!taxInput || !nameInput || !addrInput) return;

        let lastQueried = '';
        async function runLookup(force) {
            const code = taxInput.value.trim();
            if (!code || (!force && code === lastQueried)) return;
            if (code.length < 10) return;

            lastQueried = code;
            if (statusEl) {
                statusEl.textContent = 'Đang tra cứu mã số thuế...';
                statusEl.className = 'small text-muted mt-1';
            }

            try {
                const res = await fetch('/Donate/LookupTaxCode?taxCode=' + encodeURIComponent(code));
                if (!res.ok) throw new Error('HTTP ' + res.status);
                const data = await res.json();
                if (data.found) {
                    if (data.companyName) nameInput.value = data.companyName;
                    if (data.companyAddress) addrInput.value = data.companyAddress;
                    if (statusEl) {
                        statusEl.textContent = (data.status ? data.status + ' — ' : '') + (data.message || '');
                        statusEl.className = 'small text-success mt-1';
                    }
                } else if (statusEl) {
                    statusEl.textContent = data.message || 'Không tìm thấy doanh nghiệp.';
                    statusEl.className = 'small text-warning-emphasis mt-1';
                }
            } catch {
                if (statusEl) {
                    statusEl.textContent = 'Không thể tra cứu tự động lúc này. Vui lòng tự nhập tên & địa chỉ.';
                    statusEl.className = 'small text-danger mt-1';
                }
            }
        }

        if (btn) btn.addEventListener('click', () => runLookup(true));
        taxInput.addEventListener('blur', () => runLookup(false));
        taxInput.addEventListener('input', () => {
            if (taxInput.value.trim().length >= 10) runLookup(false);
        });
    };
})();
