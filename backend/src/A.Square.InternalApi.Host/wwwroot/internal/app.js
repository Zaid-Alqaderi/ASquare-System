(() => {
  "use strict";
  const state = { submissionTab: "service", conversationId: null, conversations: [], socket: null };
  const $ = (id) => document.getElementById(id);
  const error = (message) => { const node = $("global-error"); node.textContent = message; node.hidden = !message; };
  const api = async (path, options = {}) => {
    const response = await fetch(path, { credentials: "include", cache: "no-store", ...options, headers: { Accept: "application/json", ...(options.headers || {}) } });
    if (!response.ok) throw new Error(`${response.status} ${response.statusText}`);
    return response.status === 204 ? null : response.json();
  };
  const item = (title, detail) => `<div class="item"><strong>${escapeHtml(title)}</strong><small>${escapeHtml(detail)}</small></div>`;
  const escapeHtml = (value) => String(value ?? "").replace(/[&<>'"]/g, (character) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", "'": "&#39;", '"': "&quot;" })[character]);

  async function loadSubmissions() {
    const path = state.submissionTab === "service" ? "/api/internal/v1/service-requests?page=1&pageSize=20" : "/api/internal/v1/career-applications?page=1&pageSize=20";
    try {
      const page = await api(path); const rows = page.items || [];
      $("submissions").innerHTML = rows.length ? rows.map((row) => item(row.referenceCode || row.id, `${row.requesterName || row.fullName || ""} · ${row.status || "Submitted"}`)).join("") : '<p class="muted">No records in this view.</p>';
    } catch (e) { $("submissions").innerHTML = '<p class="muted">The submissions API is unavailable for this account.</p>'; }
  }
  async function loadContent() {
    try {
      const [site, departments] = await Promise.all([api("/api/internal/v1/website/site"), api("/api/internal/v1/website/departments")]);
      const rows = []; if (site) rows.push(item("Site content", "Content governance API connected"));
      for (const department of (departments.items || departments || [])) rows.push(item(department.name || department.slug, "Department services"));
      $("content").innerHTML = rows.length ? rows.join("") : '<p class="muted">No content returned.</p>';
    } catch (e) { $("content").innerHTML = '<p class="muted">Content or services are unavailable for this account.</p>'; }
  }
  async function loadConversations() {
    try {
      state.conversations = await api("/api/internal/v1/chat/conversations");
      $("conversations").innerHTML = state.conversations.length ? state.conversations.map((conversation) => `<button class="conversation ${state.conversationId === conversation.id ? "selected" : ""}" data-conversation="${conversation.id}">${escapeHtml(conversation.title || "Direct conversation")}<br><small>${escapeHtml(conversation.type || "")}</small></button>`).join("") : '<p class="muted">No conversations yet.</p>';
      document.querySelectorAll("[data-conversation]").forEach((node) => node.addEventListener("click", () => selectConversation(node.dataset.conversation)));
    } catch (e) { $("conversations").innerHTML = '<p class="muted">Chat is unavailable for this account.</p>'; }
  }
  async function selectConversation(id) { state.conversationId = id; await loadConversations(); await loadMessages(); joinRealtime(); }
  async function loadMessages() {
    if (!state.conversationId) return; try { const messages = await api(`/api/internal/v1/chat/conversations/${state.conversationId}/messages?limit=100`); $("messages").innerHTML = messages.length ? messages.map((message) => `<div class="message"><small>${escapeHtml(message.senderDisplayName)} · ${new Date(message.createdAt).toLocaleString()}</small>${escapeHtml(message.body || "(attachment)")}</div>`).join("") : '<p class="muted">No messages yet.</p>'; const node = $("messages"); node.scrollTop = node.scrollHeight; } catch (e) { $("messages").innerHTML = '<p class="muted">Messages are unavailable.</p>'; }
  }
  function joinRealtime() { if (!state.socket || state.socket.readyState !== WebSocket.OPEN || !state.conversationId) return; state.socket.send(`${JSON.stringify({ type: 1, invocationId: crypto.randomUUID(), target: "JoinConversation", arguments: [state.conversationId] })}\u001e`); }
  function connectRealtime() { const scheme = location.protocol === "https:" ? "wss" : "ws"; const socket = new WebSocket(`${scheme}://${location.host}/hubs/chat`); state.socket = socket; socket.onopen = () => { socket.send('{"protocol":"json","version":1}\u001e'); $("chat-status").textContent = "Realtime connected"; $("chat-status").classList.add("ok"); joinRealtime(); }; socket.onmessage = (event) => { for (const record of event.data.split("\u001e")) { if (!record) continue; try { const message = JSON.parse(record); if (message.type === 1 && message.target === "chatEvent") loadMessages(); } catch (_) {} } }; socket.onclose = () => { $("chat-status").textContent = "Realtime offline"; $("chat-status").classList.remove("ok"); window.setTimeout(connectRealtime, 5000); }; }
  async function sendMessage(event) { event.preventDefault(); if (!state.conversationId) return; const body = $("message-body").value.trim(); const file = $("message-file").files[0]; if (!body && !file) return; try { const attachmentIds = []; if (file) { const uploaded = await api(`/api/internal/v1/chat/conversations/${state.conversationId}/attachments`, { method: "POST", body: file, headers: { "Content-Type": file.type || "application/octet-stream", "X-ASQ-File-Name": file.name } }); attachmentIds.push(uploaded.attachmentId); } await api(`/api/internal/v1/chat/conversations/${state.conversationId}/messages`, { method: "POST", body: JSON.stringify({ clientMessageId: crypto.randomUUID(), body: body || null, attachmentIds }), headers: { "Content-Type": "application/json" } }); $("message-body").value = ""; $("message-file").value = ""; await loadMessages(); } catch (e) { error("Message could not be sent. Check the chat attachment and membership configuration."); } }

  document.querySelectorAll("[data-submission-tab]").forEach((node) => node.addEventListener("click", () => { state.submissionTab = node.dataset.submissionTab; document.querySelectorAll("[data-submission-tab]").forEach((tab) => tab.classList.toggle("active", tab === node)); loadSubmissions(); }));
  document.querySelector('[data-action="refresh-submissions"]').addEventListener("click", loadSubmissions);
  document.querySelector('[data-action="refresh-content"]').addEventListener("click", loadContent);
  $("message-form").addEventListener("submit", sendMessage);
  (async () => { try { await api("/health/live"); $("session-status").textContent = "Connected"; $("session-status").classList.add("ok"); } catch (e) { $("session-status").textContent = "Sign-in required"; } await Promise.all([loadSubmissions(), loadContent(), loadConversations()]); connectRealtime(); })();
})();
