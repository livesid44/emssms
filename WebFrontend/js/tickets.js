// Tickets Page Script
document.addEventListener('DOMContentLoaded', async () => {
    // Check authentication
    if (!auth.checkAuth()) return;

    // Display user info
    const user = auth.getUser();
    document.getElementById('userName').textContent = user.fullName;
    document.getElementById('userRole').textContent = user.role;
    document.getElementById('userAvatar').textContent = user.fullName[0].toUpperCase();

    // Show export button for managers
    if (auth.isManager()) {
        document.getElementById('exportBtn').style.display = 'inline-flex';
    }

    // Load tickets
    await loadTickets();

    // Event listeners
    document.getElementById('applyFilters').addEventListener('click', loadTickets);
    document.getElementById('exportBtn').addEventListener('click', exportTickets);
});

async function loadTickets() {
    const statusFilter = document.getElementById('statusFilter').value;
    const tbody = document.getElementById('ticketsTable');
    
    try {
        let queryParams = '';
        if (statusFilter) {
            queryParams = `?status=${statusFilter}`;
        }

        const interactions = await api.get(`/Interactions${queryParams}`);
        
        if (interactions.length === 0) {
            tbody.innerHTML = `
                <tr>
                    <td colspan="9" style="text-align: center; padding: 40px; color: var(--gray-500);">
                        No tickets found
                    </td>
                </tr>
            `;
            return;
        }

        tbody.innerHTML = interactions.map(ticket => `
            <tr>
                <td><strong>${utils.escapeHtml(ticket.ticketId)}</strong></td>
                <td>${utils.escapeHtml(ticket.name)}</td>
                <td>${utils.escapeHtml(ticket.emailId)}</td>
                <td>${utils.escapeHtml(ticket.subject || 'N/A')}</td>
                <td><span class="badge ${utils.getStatusBadgeClass(ticket.status)}">${ticket.status}</span></td>
                <td>${utils.escapeHtml(ticket.assignedToUserName || 'Unassigned')}</td>
                <td><span class="badge badge-open">${ticket.emailCount}</span></td>
                <td>${utils.formatDateShort(ticket.createdAt)}</td>
                <td>
                    <button class="btn btn-primary btn-sm" onclick="viewInteraction('${ticket.id}')">View</button>
                    ${auth.isManager() && ticket.status !== 'Resolved' ? 
                        `<button class="btn btn-secondary btn-sm" onclick="openAssignModal('${ticket.id}')">Assign</button>` : 
                        ''
                    }
                </td>
            </tr>
        `).join('');
    } catch (error) {
        tbody.innerHTML = `
            <tr>
                <td colspan="9" style="text-align: center; padding: 40px; color: var(--danger-color);">
                    Error loading tickets: ${utils.escapeHtml(error.message)}
                </td>
            </tr>
        `;
    }
}

function viewInteraction(interactionId) {
    window.location.href = `interaction.html?id=${interactionId}`;
}

function openAssignModal(interactionId) {
    document.getElementById('assignInteractionId').value = interactionId;
    document.getElementById('assignUserId').value = '';
    document.getElementById('assignModal').classList.add('show');
}

function closeAssignModal() {
    document.getElementById('assignModal').classList.remove('show');
}

async function submitAssign() {
    const interactionId = document.getElementById('assignInteractionId').value;
    const userId = parseInt(document.getElementById('assignUserId').value);

    if (!userId) {
        utils.showError('Please enter a valid user ID', 'assign-error');
        return;
    }

    try {
        await api.post(`/Interactions/${interactionId}/assign`, {
            interactionId,
            assignedToUserId: userId
        });

        closeAssignModal();
        await loadTickets();
        alert('Ticket assigned successfully');
    } catch (error) {
        utils.showError(error.message, 'assign-error');
    }
}

async function exportTickets() {
    try {
        const statusFilter = document.getElementById('statusFilter').value;
        let queryParams = '';
        if (statusFilter) {
            queryParams = `?status=${statusFilter}`;
        }

        const blob = await api.request(`/Interactions/export${queryParams}`, { method: 'POST' });
        
        // Create download link
        const url = window.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `tickets_export_${new Date().toISOString().split('T')[0]}.csv`;
        document.body.appendChild(a);
        a.click();
        window.URL.revokeObjectURL(url);
        document.body.removeChild(a);
    } catch (error) {
        alert('Error exporting tickets: ' + error.message);
    }
}
