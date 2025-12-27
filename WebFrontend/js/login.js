// Login Page Script
document.addEventListener('DOMContentLoaded', () => {
    const loginForm = document.getElementById('loginForm');

    loginForm.addEventListener('submit', async (e) => {
        e.preventDefault();
        utils.hideError();

        const username = document.getElementById('username').value;
        const password = document.getElementById('password').value;

        const submitBtn = loginForm.querySelector('button[type="submit"]');
        const btnText = submitBtn.querySelector('.btn-text');
        const btnLoader = submitBtn.querySelector('.btn-loader');

        try {
            submitBtn.disabled = true;
            btnText.style.display = 'none';
            btnLoader.style.display = 'inline-block';

            const response = await api.post('/Auth/login', {
                username,
                password
            });

            // Save token and user info
            auth.setToken(response.token);
            auth.setUser({
                username: response.username,
                fullName: response.fullName,
                role: response.role,
                email: response.email
            });

            // Redirect to dashboard
            window.location.href = 'pages/tickets.html';
        } catch (error) {
            utils.showError(error.message || 'Login failed. Please check your credentials.');
        } finally {
            submitBtn.disabled = false;
            btnText.style.display = 'inline';
            btnLoader.style.display = 'none';
        }
    });
});
