// Interaction Page Script
let currentInteractionId = null;
let currentInteraction = null;
let dispositions = [];

document.addEventListener('DOMContentLoaded', async () => {
    // Check authentication
    if (!auth.checkAuth()) return;

    // Display user info
    const user = auth.getUser();
    document.getElementById('userName').textContent = user.fullName;
    document.getElementById('userRole').textContent = user.role;
    document.getElementById('userAvatar').textContent = user.fullName[0].toUpperCase();

    // Get interaction ID from URL
    const urlParams = new URLSearchParams(window.location.search);
    currentInteractionId = urlParams.get('id');

    if (!currentInteractionId) {
        alert('No interaction ID provided');
        window.location.href = 'tickets.html';
        return;
    }

    // Load data
    await loadInteraction();
    await loadEmailThread();
    await loadDispositions();

    // Event listeners
    document.getElementById('actionType').addEventListener('change', handleActionTypeChange);
    document.getElementById('dispositionId').addEventListener('change', handleDispositionChange);
    document.getElementById('actionForm').addEventListener('submit', handleActionSubmit);
});

async function loadInteraction() {
    try {
        currentInteraction = await api.get(`/Interactions/${currentInteractionId}`);
        
        document.getElementById('interactionTitle').textContent = `Ticket: ${currentInteraction.ticketId}`;
        
        const metaHtml = `
            <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(250px, 1fr)); gap: 20px;">
                <div>
                    <strong>Ticket ID:</strong><br>
                    <span>${utils.escapeHtml(currentInteraction.ticketId)}</span>
                </div>
                <div>
                    <strong>Name:</strong><br>
                    <span>${utils.escapeHtml(currentInteraction.name)}</span>
                </div>
                <div>
                    <strong>Email:</strong><br>
                    <span>${utils.escapeHtml(currentInteraction.emailId)}</span>
                </div>
                <div>
                    <strong>Status:</strong><br>
                    <span class="badge ${utils.getStatusBadgeClass(currentInteraction.status)}">${currentInteraction.status}</span>
                </div>
                <div>
                    <strong>Assigned To:</strong><br>
                    <span>${utils.escapeHtml(currentInteraction.assignedToUserName || 'Unassigned')}</span>
                </div>
                <div>
                    <strong>Created:</strong><br>
                    <span>${utils.formatDate(currentInteraction.createdAt)}</span>
                </div>
                ${currentInteraction.resolvedAt ? `
                <div>
                    <strong>Resolved:</strong><br>
                    <span>${utils.formatDate(currentInteraction.resolvedAt)}</span>
                </div>
                ` : ''}
            </div>
        `;
        
        document.getElementById('interactionMeta').innerHTML = metaHtml;
    } catch (error) {
        document.getElementById('interactionMeta').innerHTML = `
            <div style="text-align: center; padding: 40px; color: var(--danger-color);">
                Error loading interaction: ${utils.escapeHtml(error.message)}
            </div>
        `;
    }
}

async function loadEmailThread() {
    try {
        const emails = await api.get(`/Interactions/${currentInteractionId}/emails`);
        
        if (emails.length === 0) {
            document.getElementById('emailThread').innerHTML = `
                <div style="text-align: center; padding: 40px; color: var(--gray-500);">
                    No emails found
                </div>
            `;
            return;
        }

        const threadHtml = emails.map(email => `
            <div class="email-item">
                <div class="email-item-header">
                    <div>
                        <div class="email-from">${utils.escapeHtml(email.fromEmailId)}</div>
                        <div style="font-size: 12px; color: var(--gray-500);">
                            To: ${utils.escapeHtml(email.toEmailId)}
                        </div>
                    </div>
                    <div>
                        <span class="badge ${utils.getDirectionBadgeClass(email.direction)}">${email.direction}</span>
                        <span class="email-date">${utils.formatDate(email.createdAt)}</span>
                    </div>
                </div>
                <div class="email-subject">${utils.escapeHtml(email.subject)}</div>
                <div class="email-body">
                    ${email.bodyPlainText || email.bodyHtml || 'No content'}
                </div>
                ${email.attachments && email.attachments.length > 0 ? `
                <div style="margin-top: 10px; padding-top: 10px; border-top: 1px solid var(--gray-200);">
                    <strong>Attachments (${email.attachments.length}):</strong><br>
                    ${email.attachments.map(att => `
                        <span style="display: inline-block; margin: 5px 10px 5px 0; padding: 4px 8px; background: var(--gray-100); border-radius: 4px; font-size: 12px;">
                            📎 ${utils.escapeHtml(att.fileName)} (${(att.fileSize / 1024).toFixed(1)} KB)
                        </span>
                    `).join('')}
                </div>
                ` : ''}
            </div>
        `).join('');
        
        document.getElementById('emailThread').innerHTML = threadHtml;
    } catch (error) {
        document.getElementById('emailThread').innerHTML = `
            <div style="text-align: center; padding: 40px; color: var(--danger-color);">
                Error loading emails: ${utils.escapeHtml(error.message)}
            </div>
        `;
    }
}

async function loadDispositions() {
    try {
        dispositions = await api.get('/Actions/dispositions');
        
        const dispositionSelect = document.getElementById('dispositionId');
        dispositionSelect.innerHTML = '<option value="">Select Disposition</option>' +
            dispositions.map(d => `<option value="${d.id}">${utils.escapeHtml(d.name)}</option>`).join('');
    } catch (error) {
        console.error('Error loading dispositions:', error);
    }
}

function handleActionTypeChange(e) {
    const actionType = e.target.value;
    const dispositionSection = document.getElementById('dispositionSection');
    
    if (actionType === 'Resolve') {
        dispositionSection.style.display = 'block';
    } else {
        dispositionSection.style.display = 'none';
    }
}

function handleDispositionChange(e) {
    const dispositionId = parseInt(e.target.value);
    const subDispositionSelect = document.getElementById('subDispositionId');
    
    if (!dispositionId) {
        subDispositionSelect.innerHTML = '<option value="">Select Sub-Disposition</option>';
        return;
    }
    
    const disposition = dispositions.find(d => d.id === dispositionId);
    if (disposition && disposition.subDispositions) {
        subDispositionSelect.innerHTML = '<option value="">Select Sub-Disposition</option>' +
            disposition.subDispositions.map(sd => 
                `<option value="${sd.id}">${utils.escapeHtml(sd.name)}</option>`
            ).join('');
    }
}

async function handleActionSubmit(e) {
    e.preventDefault();
    
    const actionType = document.getElementById('actionType').value;
    const remarks = document.getElementById('remarks').value;
    let dispositionId = document.getElementById('dispositionId').value;
    let subDispositionId = document.getElementById('subDispositionId').value;
    
    if (!actionType) {
        utils.showError('Please select an action type', 'action-error');
        return;
    }
    
    const actionData = {
        interactionId: currentInteractionId,
        actionType,
        dispositionId: dispositionId ? parseInt(dispositionId) : null,
        subDispositionId: subDispositionId ? parseInt(subDispositionId) : null,
        remarks
    };
    
    try {
        await api.post('/Actions', actionData);
        
        utils.showSuccess('Action recorded successfully', 'action-success');
        document.getElementById('actionForm').reset();
        document.getElementById('dispositionSection').style.display = 'none';
        
        // Reload interaction to see updated status
        await loadInteraction();
    } catch (error) {
        utils.showError(error.message, 'action-error');
    }
}

function openReplyModal() {
    if (currentInteraction) {
        document.getElementById('replyTo').value = currentInteraction.emailId;
        document.getElementById('replySubject').value = 'Re: ' + (currentInteraction.subject || '');
    }
    document.getElementById('replyModal').classList.add('show');
}

function closeReplyModal() {
    document.getElementById('replyModal').classList.remove('show');
}

async function submitReply() {
    const replyTo = document.getElementById('replyTo').value;
    const subject = document.getElementById('replySubject').value;
    const bodyHtml = document.getElementById('replyBodyHtml').value;
    
    if (!replyTo || !subject || !bodyHtml) {
        utils.showError('All fields are required', 'reply-error');
        return;
    }
    
    try {
        await api.post('/Actions/reply', {
            interactionId: currentInteractionId,
            toEmailId: replyTo,
            subject,
            bodyHtml,
            bodyPlainText: bodyHtml.replace(/<[^>]*>/g, '') // Strip HTML for plain text
        });
        
        closeReplyModal();
        await loadEmailThread();
        alert('Reply saved successfully');
    } catch (error) {
        utils.showError(error.message, 'reply-error');
    }
}
