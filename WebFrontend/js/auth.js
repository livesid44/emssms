// Authentication Helper
const auth = {
    getToken: () => localStorage.getItem('token'),
    getUser: () => JSON.parse(localStorage.getItem('user') || 'null'),
    setToken: (token) => localStorage.setItem('token', token),
    setUser: (user) => localStorage.setItem('user', JSON.stringify(user)),
    logout: () => {
        localStorage.removeItem('token');
        localStorage.removeItem('user');
        window.location.href = 'index.html';
    },
    isAuthenticated: () => {
        const token = auth.getToken();
        return token !== null && token !== '';
    },
    isManager: () => {
        const user = auth.getUser();
        return user && user.role === 'Manager';
    },
    checkAuth: () => {
        if (!auth.isAuthenticated()) {
            window.location.href = 'index.html';
            return false;
        }
        return true;
    }
};

// API Helper
const api = {
    async request(endpoint, options = {}) {
        const token = auth.getToken();
        const headers = {
            'Content-Type': 'application/json',
            ...(token && { 'Authorization': `Bearer ${token}` }),
            ...options.headers
        };

        try {
            const response = await fetch(`${CONFIG.API_BASE_URL}${endpoint}`, {
                ...options,
                headers
            });

            if (response.status === 401) {
                auth.logout();
                throw new Error('Unauthorized');
            }

            if (!response.ok) {
                const error = await response.json().catch(() => ({ message: 'An error occurred' }));
                throw new Error(error.message || `HTTP error! status: ${response.status}`);
            }

            // Check if response is a file (for export)
            const contentType = response.headers.get('content-type');
            if (contentType && contentType.includes('text/csv')) {
                return response.blob();
            }

            return await response.json();
        } catch (error) {
            console.error('API Error:', error);
            throw error;
        }
    },

    get(endpoint) {
        return this.request(endpoint, { method: 'GET' });
    },

    post(endpoint, data) {
        return this.request(endpoint, {
            method: 'POST',
            body: JSON.stringify(data)
        });
    },

    put(endpoint, data) {
        return this.request(endpoint, {
            method: 'PUT',
            body: JSON.stringify(data)
        });
    },

    delete(endpoint) {
        return this.request(endpoint, { method: 'DELETE' });
    }
};

// Utility Functions
const utils = {
    showError(message, elementId = 'error-message') {
        const el = document.getElementById(elementId);
        if (el) {
            el.textContent = message;
            el.style.display = 'block';
        }
    },

    hideError(elementId = 'error-message') {
        const el = document.getElementById(elementId);
        if (el) {
            el.style.display = 'none';
        }
    },

    showSuccess(message, elementId = 'success-message') {
        const el = document.getElementById(elementId);
        if (el) {
            el.textContent = message;
            el.style.display = 'block';
        }
    },

    formatDate(dateString) {
        if (!dateString) return '';
        const date = new Date(dateString);
        return date.toLocaleString();
    },

    formatDateShort(dateString) {
        if (!dateString) return '';
        const date = new Date(dateString);
        return date.toLocaleDateString();
    },

    escapeHtml(text) {
        const div = document.createElement('div');
        div.textContent = text;
        return div.innerHTML;
    },

    getStatusBadgeClass(status) {
        const map = {
            'Open': 'badge-open',
            'Assigned': 'badge-assigned',
            'Resolved': 'badge-resolved'
        };
        return map[status] || 'badge-open';
    },

    getDirectionBadgeClass(direction) {
        const map = {
            'Incoming': 'badge-incoming',
            'Outgoing': 'badge-outgoing'
        };
        return map[direction] || 'badge-incoming';
    }
};
