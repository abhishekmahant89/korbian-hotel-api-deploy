using System;

namespace MyApi.Services;

public static class KitchenDisplayHtmlGenerator
{
    public static string Render()
    {
        return """
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no">
    <title>👨‍🍳 Kitchen Display System (KDS) - Royal Spice</title>
    <style>
        :root {
            --bg-dark: #090d16;
            --bg-card: #151d30;
            --border: #263352;
            --primary: #f59e0b;
            --blue: #38bdf8;
            --green: #10b981;
            --red: #ef4444;
            --text-main: #f8fafc;
            --text-muted: #94a3b8;
        }

        * {
            box-sizing: border-box;
            margin: 0;
            padding: 0;
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
            -webkit-tap-highlight-color: transparent;
        }

        body {
            background-color: var(--bg-dark);
            color: var(--text-main);
            min-height: 100vh;
            padding: 12px;
        }

        /* Top Header */
        header {
            background: #111827;
            border: 1px solid var(--border);
            border-radius: 12px;
            padding: 12px 18px;
            display: flex;
            align-items: center;
            justify-content: space-between;
            flex-wrap: wrap;
            gap: 12px;
            margin-bottom: 14px;
        }

        .header-title {
            display: flex;
            align-items: center;
            gap: 12px;
        }

        .header-title h1 {
            font-size: 18px;
            font-weight: 800;
            color: var(--primary);
            letter-spacing: 0.5px;
        }

        .header-title p {
            font-size: 11px;
            color: var(--text-muted);
        }

        /* Stats & Controls */
        .header-controls {
            display: flex;
            align-items: center;
            gap: 10px;
            flex-wrap: wrap;
        }

        .filter-btn {
            background: var(--bg-card);
            border: 1px solid var(--border);
            color: var(--text-muted);
            padding: 7px 14px;
            border-radius: 8px;
            font-size: 12px;
            font-weight: 700;
            cursor: pointer;
            transition: all 0.2s;
        }

        .filter-btn.active {
            background: var(--primary);
            color: #0f172a;
            border-color: var(--primary);
        }

        .btn-sound {
            background: #1e293b;
            border: 1px solid #334155;
            color: #38bdf8;
            padding: 7px 12px;
            border-radius: 8px;
            font-size: 12px;
            font-weight: bold;
            cursor: pointer;
        }

        /* Grid */
        .kds-grid {
            display: grid;
            grid-template-columns: repeat(auto-fill, minmax(320px, 1fr));
            gap: 14px;
        }

        /* Order Card */
        .order-card {
            background: var(--bg-card);
            border: 2px solid var(--border);
            border-radius: 14px;
            padding: 16px;
            display: flex;
            flex-direction: column;
            justify-content: space-between;
            transition: all 0.2s;
            position: relative;
        }

        .order-card.priority-urgent {
            border-color: #ef4444;
            box-shadow: 0 0 15px rgba(239, 68, 68, 0.25);
        }

        .order-card.status-preparing {
            border-color: #38bdf8;
        }

        .order-card.status-ready {
            border-color: #10b981;
            background: #0f241d;
        }

        /* Card Header */
        .card-top {
            display: flex;
            align-items: center;
            justify-content: space-between;
            margin-bottom: 10px;
        }

        .table-badge {
            background: #d97706;
            color: white;
            font-size: 14px;
            font-weight: 800;
            padding: 4px 10px;
            border-radius: 8px;
        }

        .table-badge.counter {
            background: #475569;
        }

        .timer-badge {
            font-family: monospace;
            font-size: 13px;
            font-weight: bold;
            padding: 4px 8px;
            border-radius: 6px;
            background: #1e293b;
            color: #10b981;
        }

        .timer-badge.warning {
            background: #78350f;
            color: #fde047;
        }

        .timer-badge.danger {
            background: #7f1d1d;
            color: #fca5a5;
            animation: pulse 1.5s infinite;
        }

        @keyframes pulse {
            0%, 100% { opacity: 1; }
            50% { opacity: 0.6; }
        }

        .card-meta {
            font-size: 11px;
            color: var(--text-muted);
            margin-bottom: 8px;
            display: flex;
            justify-content: space-between;
        }

        .priority-btn {
            background: #ef4444;
            color: white;
            border: none;
            padding: 3px 8px;
            border-radius: 6px;
            font-size: 10px;
            font-weight: bold;
            cursor: pointer;
        }

        .priority-btn.normal {
            background: #334155;
            color: #cbd5e1;
        }

        .notes-box {
            background: #422006;
            border-left: 3px solid #f59e0b;
            color: #fef08a;
            padding: 6px 10px;
            border-radius: 4px;
            font-size: 12px;
            font-weight: bold;
            margin-bottom: 10px;
        }

        /* Items Checklist */
        .items-list {
            margin-bottom: 14px;
            display: flex;
            flex-direction: column;
            gap: 8px;
        }

        .item-row {
            display: flex;
            align-items: center;
            justify-content: space-between;
            background: #0d1527;
            padding: 8px 10px;
            border-radius: 8px;
            cursor: pointer;
            user-select: none;
            transition: background 0.15s;
        }

        .item-row:hover {
            background: #1a2540;
        }

        .item-row.done {
            background: #064e3b;
            text-decoration: line-through;
            opacity: 0.75;
        }

        .item-left {
            display: flex;
            align-items: center;
            gap: 10px;
        }

        .checkbox-custom {
            width: 20px;
            height: 20px;
            border-radius: 5px;
            border: 2px solid #64748b;
            display: flex;
            align-items: center;
            justify-content: center;
            font-size: 12px;
            font-weight: bold;
        }

        .item-row.done .checkbox-custom {
            background: #10b981;
            border-color: #10b981;
            color: white;
        }

        .item-name {
            font-size: 14px;
            font-weight: 700;
        }

        .item-qty {
            background: #38bdf8;
            color: #0f172a;
            padding: 3px 8px;
            border-radius: 12px;
            font-size: 12px;
            font-weight: 800;
        }

        /* Action Buttons */
        .card-actions {
            display: flex;
            gap: 8px;
            margin-top: 10px;
        }

        .btn-action {
            flex: 1;
            padding: 10px;
            border-radius: 8px;
            font-size: 13px;
            font-weight: 800;
            border: none;
            cursor: pointer;
            transition: opacity 0.2s;
            text-align: center;
        }

        .btn-action:active {
            transform: scale(0.98);
        }

        .btn-start {
            background: #0284c7;
            color: white;
        }

        .btn-ready {
            background: #10b981;
            color: white;
        }

        .btn-complete {
            background: #475569;
            color: white;
        }

        /* Empty State */
        .empty-kds {
            text-align: center;
            padding: 60px 20px;
            color: var(--text-muted);
            grid-column: 1 / -1;
        }
    </style>
</head>
<body>

    <header>
        <div class="header-title">
            <span style="font-size: 28px;">👨‍🍳</span>
            <div>
                <h1>KITCHEN DISPLAY SYSTEM (KDS)</h1>
                <p>Live Kitchen Orders from Online Web Menu &amp; POS</p>
            </div>
        </div>

        <div class="header-controls">
            <button class="filter-btn active" onclick="setFilter('all')">All (<span id="cntAll">0</span>)</button>
            <button class="filter-btn" onclick="setFilter('Pending')">🟡 Pending (<span id="cntPending">0</span>)</button>
            <button class="filter-btn" onclick="setFilter('Preparing')">🔵 Cooking (<span id="cntPreparing">0</span>)</button>
            <button class="filter-btn" onclick="setFilter('Ready')">🟢 Ready (<span id="cntReady">0</span>)</button>
            <button class="btn-sound" id="btnSound" onclick="toggleSound()">🔔 Sound: ON</button>
        </div>
    </header>

    <div class="kds-grid" id="ordersGrid">
        <div class="empty-kds">
            <div style="font-size: 40px; margin-bottom: 10px;">🍽️</div>
            <h3>No pending kitchen orders!</h3>
            <p>New orders from Web Menu or POS will ring here instantly.</p>
        </div>
    </div>

    <script>
        let currentFilter = 'all';
        let isSoundEnabled = true;
        let knownOrderIds = new Set();
        let isFirstLoad = true;

        // Web Audio Synthesizer Chime
        function playChime() {
            if (!isSoundEnabled) return;
            try {
                const ctx = new (window.AudioContext || window.webkitAudioContext)();
                const now = ctx.currentTime;
                
                // Beep 1 (High tone)
                const osc1 = ctx.createOscillator();
                const gain1 = ctx.createGain();
                osc1.type = 'sine';
                osc1.frequency.setValueAtTime(880, now);
                gain1.gain.setValueAtTime(0.3, now);
                gain1.gain.exponentialRampToValueAtTime(0.01, now + 0.3);
                osc1.connect(gain1);
                gain1.connect(ctx.destination);
                osc1.start(now);
                osc1.stop(now + 0.3);

                // Beep 2 (Higher tone)
                const osc2 = ctx.createOscillator();
                const gain2 = ctx.createGain();
                osc2.type = 'sine';
                osc2.frequency.setValueAtTime(1320, now + 0.15);
                gain2.gain.setValueAtTime(0.3, now + 0.15);
                gain2.gain.exponentialRampToValueAtTime(0.01, now + 0.5);
                osc2.connect(gain2);
                gain2.connect(ctx.destination);
                osc2.start(now + 0.15);
                osc2.stop(now + 0.5);
            } catch (e) {
                console.log('AudioContext error:', e);
            }
        }

        function toggleSound() {
            isSoundEnabled = !isSoundEnabled;
            document.getElementById('btnSound').innerText = isSoundEnabled ? '🔔 Sound: ON' : '🔇 Sound: OFF';
            if (isSoundEnabled) playChime();
        }

        function setFilter(filter) {
            currentFilter = filter;
            document.querySelectorAll('.filter-btn').forEach(b => b.classList.remove('active'));
            event.target.classList.add('active');
            renderOrders(cachedOrders);
        }

        let cachedOrders = [];

        async function fetchOrders() {
            try {
                const res = await fetch('/api/kitchen/orders');
                if (!res.ok) return;
                const orders = await res.json();
                cachedOrders = orders;

                // Detect new orders to play sound chime
                let hasNewOrder = false;
                orders.forEach(o => {
                    if (!knownOrderIds.has(o.id) && o.status === 'Pending') {
                        hasNewOrder = true;
                    }
                    knownOrderIds.add(o.id);
                });

                if (hasNewOrder && !isFirstLoad) {
                    playChime();
                }
                isFirstLoad = false;

                // Update counts
                document.getElementById('cntAll').innerText = orders.length;
                document.getElementById('cntPending').innerText = orders.filter(o => o.status === 'Pending').length;
                document.getElementById('cntPreparing').innerText = orders.filter(o => o.status === 'Preparing').length;
                document.getElementById('cntReady').innerText = orders.filter(o => o.status === 'Ready').length;

                renderOrders(orders);
            } catch (err) {
                console.error('Fetch kitchen orders error:', err);
            }
        }

        function formatTimer(minutes) {
            if (minutes < 1) return '< 1 min';
            return `${minutes} min`;
        }

        function renderOrders(orders) {
            const grid = document.getElementById('ordersGrid');
            const filtered = currentFilter === 'all' 
                ? orders 
                : orders.filter(o => o.status.toLowerCase() === currentFilter.toLowerCase());

            if (filtered.length === 0) {
                grid.innerHTML = `
                    <div class="empty-kds">
                        <div style="font-size: 40px; margin-bottom: 10px;">🍽️</div>
                        <h3>No orders in this tab</h3>
                        <p>Kitchen queue is clean and clear.</p>
                    </div>`;
                return;
            }

            grid.innerHTML = filtered.map(order => {
                const isUrgent = order.priority === 1;
                const elapsed = order.elapsedMinutes || 0;
                let timerClass = 'timer-badge';
                if (elapsed >= 15) timerClass += ' danger';
                else if (elapsed >= 8) timerClass += ' warning';

                const itemsHtml = (order.items || []).map((it, idx) => `
                    <div class="item-row ${it.isDone ? 'done' : ''}" onclick="toggleItem(${order.id}, ${idx})">
                        <div class="item-left">
                            <div class="checkbox-custom">${it.isDone ? '✓' : ''}</div>
                            <span class="item-name">${it.name}</span>
                        </div>
                        <span class="item-qty">x${it.quantity}</span>
                    </div>
                `).join('');

                let actionHtml = '';
                if (order.status === 'Pending') {
                    actionHtml = `<button class="btn-action btn-start" onclick="updateStatus(${order.id}, 'Preparing')">🔥 Start Cooking</button>`;
                } else if (order.status === 'Preparing') {
                    actionHtml = `<button class="btn-action btn-ready" onclick="updateStatus(${order.id}, 'Ready')">✅ Mark as Ready</button>`;
                } else if (order.status === 'Ready') {
                    actionHtml = `<button class="btn-action btn-complete" onclick="updateStatus(${order.id}, 'Completed')">🍽️ Order Served (Done)</button>`;
                }

                return `
                    <div class="order-card status-${order.status.toLowerCase()} ${isUrgent ? 'priority-urgent' : ''}">
                        <div>
                            <div class="card-top">
                                <span class="table-badge ${order.tableNumber === 'Counter' ? 'counter' : ''}">
                                    ${order.tableNumber.toUpperCase()}
                                </span>
                                <span class="${timerClass}">⏱️ ${formatTimer(elapsed)}</span>
                            </div>

                            <div class="card-meta">
                                <span>#${order.orderNumber} • ${order.source}</span>
                                <button class="priority-btn ${isUrgent ? '' : 'normal'}" onclick="togglePriority(${order.id}, ${order.priority})">
                                    ${isUrgent ? '⚡ RUSH / 1st Priority' : 'Normal Priority'}
                                </button>
                            </div>

                            ${order.customerName ? `<div style="font-size: 12px; margin-bottom: 6px; font-weight: bold;">👤 ${order.customerName}</div>` : ''}

                            ${order.notes ? `<div class="notes-box">📝 Notes: ${order.notes}</div>` : ''}

                            <div class="items-list">
                                ${itemsHtml}
                            </div>
                        </div>

                        <div class="card-actions">
                            ${actionHtml}
                        </div>
                    </div>
                `;
            }).join('');
        }

        async function updateStatus(orderId, newStatus) {
            try {
                await fetch(`/api/kitchen/orders/${orderId}/status`, {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ status: newStatus })
                });
                fetchOrders();
            } catch (err) {
                alert('Error updating status: ' + err.message);
            }
        }

        async function toggleItem(orderId, itemIndex) {
            try {
                await fetch(`/api/kitchen/orders/${orderId}/items/${itemIndex}/toggle`, {
                    method: 'POST'
                });
                fetchOrders();
            } catch (err) {
                console.error(err);
            }
        }

        async function togglePriority(orderId, currentPriority) {
            const newPriority = currentPriority === 1 ? 2 : 1;
            try {
                await fetch(`/api/kitchen/orders/${orderId}/priority`, {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ priority: newPriority })
                });
                fetchOrders();
            } catch (err) {
                console.error(err);
            }
        }

        // Auto refresh every 3 seconds
        setInterval(fetchOrders, 3000);
        fetchOrders();
    </script>
</body>
</html>
""";
    }
}
