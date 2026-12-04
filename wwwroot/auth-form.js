document.addEventListener('click', event => {
    const closeMailbox = event.target.closest('[data-close-demo-mailbox]');
    if (closeMailbox) {
        closeMailbox.closest('.demo-mailbox').hidden = true;
        return;
    }
    const button = event.target.closest('button[data-demo-email], button[data-toggle-password]');
    if (!button)
        return;

    const form = document.getElementById('portal-login-form');
    const password = form.elements.namedItem('password');
    if (button.hasAttribute('data-demo-email')) {
        form.elements.namedItem('email').value = button.dataset.demoEmail;
        password.value = 'Demo@123';
        form.querySelector('button[type=submit]').focus();
    } else {
        const visible = password.type === 'password';
        password.type = visible ? 'text' : 'password';
        button.textContent = visible ? 'Ẩn' : 'Hiện';
        button.setAttribute('aria-label', visible ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
    }
});

const otpCountdown = document.querySelector('[data-otp-seconds]');
if (otpCountdown) {
    const expires = Date.now() + Number(otpCountdown.dataset.otpSeconds) * 1000;
    const timer = setInterval(() => {
        const left = Math.max(0, Math.ceil((expires - Date.now()) / 1000));
        const minutes = String(Math.floor(left / 60)).padStart(2, '0');
        const seconds = String(left % 60).padStart(2, '0');
        otpCountdown.textContent = minutes + ':' + seconds;
        if (left === 0)
            clearInterval(timer);
    }, 1000);
}

const resendCountdown = document.querySelector('[data-resend-seconds]');
if (resendCountdown) {
    const availableAt = Date.now() + Number(resendCountdown.dataset.resendSeconds) * 1000;
    const timer = setInterval(() => {
        const left = Math.ceil((availableAt - Date.now()) / 1000);
        if (left > 0) {
            resendCountdown.textContent = ` (${left}s)`;
        } else {
            resendCountdown.closest('button').disabled = false;
            resendCountdown.remove();
            clearInterval(timer);
        }
    }, 1000);
}

customElements.define('portal-otp', class extends HTMLElement {
    connectedCallback() {
        this.addEventListener('input', this.onInput);
        this.addEventListener('paste', this.onPaste);
        this.addEventListener('keydown', this.onKeyDown);
    }

    disconnectedCallback() {
        this.removeEventListener('input', this.onInput);
        this.removeEventListener('paste', this.onPaste);
        this.removeEventListener('keydown', this.onKeyDown);
    }

    onInput(event) {
        const digits = event.target.value.replace(/[^0-9]/g, '');
        event.target.value = '';
        if (digits)
            this.fill(event.target, digits);
    }

    onPaste(event) {
        const digits = event.clipboardData?.getData('text').replace(/[^0-9]/g, '');
        if (!digits)
            return;

        event.preventDefault();
        this.fill(event.target, digits);
    }

    onKeyDown(event) {
        const neighbor = event.key === 'ArrowLeft' || (event.key === 'Backspace' && !event.target.value)
            ? event.target.previousElementSibling
            : event.key === 'ArrowRight' ? event.target.nextElementSibling : null;
        if (neighbor) {
            event.preventDefault();
            neighbor.focus();
            neighbor.select();
        }
    }

    fill(target, digits) {
        const boxes = [...this.querySelectorAll('input')];
        const start = digits.length >= boxes.length ? 0 : boxes.indexOf(target);
        const count = Math.min(digits.length, boxes.length - start);
        for (let index = 0; index < count; index++)
            boxes[start + index].value = digits[index];

        if (boxes.every(box => /^[0-9]$/.test(box.value))) {
            target.form.requestSubmit();
            return;
        }

        const next = boxes[Math.min(start + count, boxes.length - 1)];
        next.focus();
        next.select();
    }
});
