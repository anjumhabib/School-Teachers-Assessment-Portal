export function showToast(message: string, durationMs: number = 3200): void {
  let toastEl = document.getElementById('toast');
  if (!toastEl) {
    toastEl = document.createElement('div');
    toastEl.id = 'toast';
    toastEl.className = 'toast';
    document.body.appendChild(toastEl);
  }

  toastEl.textContent = message;
  toastEl.style.display = 'block';

  setTimeout(() => {
    if (toastEl) toastEl.style.display = 'none';
  }, durationMs);
}

export function openModal(title: string, bodyHtml: string, footerHtml: string = ''): void {
  closeModal();

  const cover = document.createElement('div');
  cover.id = 'active-modal-cover';
  cover.className = 'modal-cover';

  cover.innerHTML = `
    <div class="modal">
      <div class="modal-h">
        <h3 class="section-title">${title}</h3>
        <button class="btn sm" id="btn-close-modal">✕</button>
      </div>
      <div class="modal-b">${bodyHtml}</div>
      ${footerHtml ? `<div class="modal-f">${footerHtml}</div>` : ''}
    </div>
  `;

  document.body.appendChild(cover);
  document.getElementById('btn-close-modal')?.addEventListener('click', closeModal);
  cover.addEventListener('click', (e) => {
    if (e.target === cover) closeModal();
  });
}

export function closeModal(): void {
  const existing = document.getElementById('active-modal-cover');
  if (existing) existing.remove();
}
