using System;

namespace MyApi.Services;

public static class DigitalMenuHtmlGenerator
{
    public static string Render(string? tableNumber)
    {
        var table = string.IsNullOrWhiteSpace(tableNumber) ? "T-01" : tableNumber.Trim().ToUpper();

        return $$"""
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no">
    <title>🍽️ Digital Menu - Table {{table}}</title>
    <style>
        :root {
            --primary: #f59e0b;
            --primary-dark: #d97706;
            --success: #10b981;
            --bg-dark: #0b132b;
            --bg-card: #1c2541;
            --bg-card-hover: #243059;
            --text-main: #f8fafc;
            --text-muted: #94a3b8;
            --border: #334155;
            --danger: #ef4444;
        }

        * {
            box-sizing: border-box;
            margin: 0;
            padding: 0;
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, Helvetica, Arial, sans-serif;
            -webkit-tap-highlight-color: transparent;
        }

        body {
            background-color: var(--bg-dark);
            color: var(--text-main);
            min-height: 100vh;
            padding-bottom: 90px;
        }

        /* Top Header */
        header {
            position: sticky;
            top: 0;
            z-index: 50;
            background: rgba(11, 19, 43, 0.95);
            backdrop-filter: blur(10px);
            border-bottom: 1px solid var(--border);
            padding: 12px 16px;
            display: flex;
            align-items: center;
            justify-content: space-between;
        }

        .brand {
            display: flex;
            align-items: center;
            gap: 10px;
        }

        .brand-icon {
            font-size: 26px;
        }

        .brand-text h1 {
            font-size: 16px;
            font-weight: 800;
            color: var(--primary);
            letter-spacing: 0.5px;
        }

        .brand-text p {
            font-size: 11px;
            color: var(--text-muted);
        }

        .table-pill {
            background: #d97706;
            color: white;
            padding: 5px 12px;
            border-radius: 20px;
            font-size: 13px;
            font-weight: 700;
            display: flex;
            align-items: center;
            gap: 6px;
            box-shadow: 0 2px 8px rgba(217, 119, 6, 0.4);
        }

        .btn-view-bill {
            background: #0284c7;
            color: white;
            border: none;
            padding: 6px 12px;
            border-radius: 8px;
            font-size: 12px;
            font-weight: 600;
            cursor: pointer;
            display: flex;
            align-items: center;
            gap: 5px;
        }

        /* Search & Filter */
        .controls-bar {
            padding: 12px 16px 6px;
        }

        .search-box {
            position: relative;
            margin-bottom: 12px;
        }

        .search-box input {
            width: 100%;
            background: var(--bg-card);
            border: 1px solid var(--border);
            padding: 11px 16px 11px 40px;
            border-radius: 12px;
            color: white;
            font-size: 14px;
            outline: none;
            transition: all 0.2s;
        }

        .search-box input:focus {
            border-color: var(--primary);
            box-shadow: 0 0 0 2px rgba(245, 158, 11, 0.2);
        }

        .search-icon {
            position: absolute;
            left: 14px;
            top: 50%;
            transform: translateY(-50%);
            color: var(--text-muted);
            font-size: 16px;
        }

        .categories-scroll {
            display: flex;
            gap: 8px;
            overflow-x: auto;
            padding-bottom: 6px;
            scrollbar-width: none;
        }

        .categories-scroll::-webkit-scrollbar {
            display: none;
        }

        .cat-btn {
            background: var(--bg-card);
            border: 1px solid var(--border);
            color: var(--text-muted);
            padding: 7px 14px;
            border-radius: 20px;
            font-size: 13px;
            font-weight: 600;
            white-space: nowrap;
            cursor: pointer;
            transition: all 0.2s;
        }

        .cat-btn.active {
            background: var(--primary);
            color: #0b132b;
            border-color: var(--primary);
            font-weight: 700;
        }

        /* Menu Grid */
        .menu-container {
            padding: 12px 16px;
            display: grid;
            grid-template-columns: 1fr;
            gap: 12px;
        }

        @media (min-width: 640px) {
            .menu-container {
                grid-template-columns: repeat(2, 1fr);
            }
        }

        .item-card {
            background: var(--bg-card);
            border: 1px solid var(--border);
            border-radius: 14px;
            padding: 14px;
            display: flex;
            justify-content: space-between;
            align-items: center;
            gap: 12px;
            transition: transform 0.15s, border-color 0.15s;
        }

        .item-card:hover {
            border-color: #475569;
        }

        .item-info {
            flex: 1;
        }

        .veg-badge {
            display: inline-block;
            font-size: 10px;
            font-weight: 700;
            padding: 2px 6px;
            border-radius: 4px;
            margin-bottom: 6px;
        }

        .veg-badge.veg {
            background: rgba(16, 185, 129, 0.2);
            color: #10b981;
            border: 1px solid #10b981;
        }

        .veg-badge.non-veg {
            background: rgba(239, 68, 68, 0.2);
            color: #ef4444;
            border: 1px solid #ef4444;
        }

        .item-name {
            font-size: 15px;
            font-weight: 700;
            color: var(--text-main);
            margin-bottom: 4px;
        }

        .item-category {
            font-size: 11px;
            color: var(--text-muted);
            margin-bottom: 6px;
        }

        .item-price {
            font-size: 16px;
            font-weight: 800;
            color: #fcd34d;
        }

        .item-action {
            display: flex;
            flex-direction: column;
            align-items: center;
            justify-content: center;
            min-width: 80px;
        }

        .item-icon {
            font-size: 32px;
            margin-bottom: 6px;
        }

        .btn-add {
            background: var(--primary);
            color: #0b132b;
            border: none;
            padding: 7px 18px;
            border-radius: 20px;
            font-size: 13px;
            font-weight: 700;
            cursor: pointer;
            box-shadow: 0 2px 6px rgba(245, 158, 11, 0.3);
            transition: transform 0.1s;
        }

        .btn-add:active {
            transform: scale(0.95);
        }

        .qty-stepper {
            display: flex;
            align-items: center;
            background: #0f172a;
            border: 1px solid var(--primary);
            border-radius: 20px;
            overflow: hidden;
        }

        .btn-step {
            background: transparent;
            color: var(--primary);
            border: none;
            width: 28px;
            height: 28px;
            font-size: 16px;
            font-weight: 800;
            cursor: pointer;
            display: flex;
            align-items: center;
            justify-content: center;
        }

        .qty-val {
            font-size: 13px;
            font-weight: 700;
            padding: 0 6px;
            color: white;
            min-width: 20px;
            text-align: center;
        }

        /* Floating Bottom Cart Bar */
        .bottom-cart {
            position: fixed;
            bottom: 0;
            left: 0;
            right: 0;
            background: #111c3a;
            border-top: 1px solid var(--border);
            padding: 12px 18px;
            display: flex;
            justify-content: space-between;
            align-items: center;
            z-index: 40;
            box-shadow: 0 -4px 16px rgba(0, 0, 0, 0.4);
            transform: translateY(100%);
            transition: transform 0.25s ease-out;
        }

        .bottom-cart.visible {
            transform: translateY(0);
        }

        .cart-summary h4 {
            font-size: 15px;
            font-weight: 800;
            color: #fcd34d;
        }

        .cart-summary p {
            font-size: 11px;
            color: var(--text-muted);
        }

        .btn-view-order {
            background: var(--success);
            color: white;
            border: none;
            padding: 10px 20px;
            border-radius: 10px;
            font-size: 14px;
            font-weight: 700;
            cursor: pointer;
            display: flex;
            align-items: center;
            gap: 8px;
            box-shadow: 0 4px 12px rgba(16, 185, 129, 0.35);
        }

        /* Modals & Drawers */
        .modal-overlay {
            position: fixed;
            top: 0;
            left: 0;
            right: 0;
            bottom: 0;
            background: rgba(0, 0, 0, 0.7);
            backdrop-filter: blur(4px);
            z-index: 100;
            display: none;
            justify-content: center;
            align-items: flex-end;
        }

        .modal-overlay.active {
            display: flex;
        }

        .modal-sheet {
            background: #131f3f;
            border-top: 2px solid var(--primary);
            border-radius: 20px 20px 0 0;
            width: 100%;
            max-width: 500px;
            max-height: 85vh;
            display: flex;
            flex-direction: column;
            animation: slideUp 0.25s ease-out;
            padding: 18px 20px 24px;
            overflow-y: auto;
        }

        @keyframes slideUp {
            from { transform: translateY(100%); }
            to { transform: translateY(0); }
        }

        .modal-header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 14px;
            padding-bottom: 10px;
            border-bottom: 1px solid var(--border);
        }

        .modal-title {
            font-size: 17px;
            font-weight: 800;
            color: var(--primary);
        }

        .btn-close {
            background: transparent;
            border: none;
            color: var(--text-muted);
            font-size: 22px;
            cursor: pointer;
        }

        .order-lines-list {
            margin-bottom: 14px;
            max-height: 200px;
            overflow-y: auto;
        }

        .order-row {
            display: flex;
            justify-content: space-between;
            align-items: center;
            padding: 8px 0;
            border-bottom: 1px solid rgba(51, 65, 85, 0.5);
            font-size: 14px;
        }

        .form-group {
            margin-bottom: 12px;
        }

        .form-group label {
            display: block;
            font-size: 12px;
            font-weight: 600;
            color: var(--text-muted);
            margin-bottom: 5px;
        }

        .form-group input, .form-group textarea {
            width: 100%;
            background: var(--bg-dark);
            border: 1px solid var(--border);
            padding: 10px 12px;
            border-radius: 8px;
            color: white;
            font-size: 13px;
            outline: none;
        }

        .bill-calc {
            background: var(--bg-dark);
            border-radius: 10px;
            padding: 10px 14px;
            margin: 12px 0 16px;
        }

        .calc-row {
            display: flex;
            justify-content: space-between;
            font-size: 12px;
            color: var(--text-muted);
            margin-bottom: 4px;
        }

        .calc-row.total {
            font-size: 16px;
            font-weight: 800;
            color: #fcd34d;
            border-top: 1px dashed var(--border);
            padding-top: 6px;
            margin-top: 6px;
        }

        .btn-place-order {
            background: var(--success);
            color: white;
            border: none;
            width: 100%;
            padding: 13px;
            border-radius: 12px;
            font-size: 15px;
            font-weight: 800;
            cursor: pointer;
            box-shadow: 0 4px 14px rgba(16, 185, 129, 0.4);
            transition: all 0.2s;
        }

        .btn-place-order:disabled {
            opacity: 0.5;
            cursor: not-allowed;
        }

        /* UPI Payment Modal */
        .qr-card {
            background: white;
            border-radius: 16px;
            padding: 16px;
            text-align: center;
            margin: 14px auto;
            max-width: 250px;
            box-shadow: 0 4px 20px rgba(0, 0, 0, 0.5);
        }

        .qr-card img {
            width: 100%;
            height: auto;
            display: block;
        }

        .upi-apps-grid {
            display: grid;
            grid-template-columns: repeat(2, 1fr);
            gap: 8px;
            margin-top: 12px;
        }

        .btn-upi-app {
            background: var(--bg-card);
            border: 1px solid var(--border);
            color: white;
            padding: 10px;
            border-radius: 8px;
            font-size: 12px;
            font-weight: 700;
            text-decoration: none;
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 6px;
        }

        .btn-confirm-paid {
            background: #2563eb;
            color: white;
            border: none;
            width: 100%;
            padding: 12px;
            border-radius: 10px;
            font-size: 14px;
            font-weight: 700;
            margin-top: 12px;
            cursor: pointer;
        }

        /* Empty state */
        .empty-state {
            text-align: center;
            padding: 40px 20px;
            color: var(--text-muted);
        }
    </style>
</head>
<body>

    <!-- Header -->
    <header>
        <div class="brand">
            <div class="brand-icon">👑</div>
            <div class="brand-text">
                <h1>ROYAL RESTAURANT</h1>
                <p>Digital Menu &amp; Smart Dining</p>
            </div>
        </div>

        <div style="display: flex; align-items: center; gap: 8px;">
            <div class="table-pill">
                <span>🍽️</span>
                <span id="currentTableDisplay">{{table}}</span>
            </div>
            <button class="btn-view-bill" onclick="openBillModal()">
                <span>💳</span> Bill
            </button>
        </div>
    </header>

    <!-- Search & Categories Bar -->
    <div class="controls-bar">
        <div class="search-box">
            <span class="search-icon">🔍</span>
            <input type="text" id="searchInput" placeholder="Search dishes (Pizza, Coffee, Noodles...)" oninput="filterMenu()">
        </div>

        <div class="categories-scroll" id="categoriesBar">
            <button class="cat-btn active" onclick="selectCategory('All', this)">All Items</button>
            <button class="cat-btn" onclick="selectCategory('Food', this)">🍕 Food</button>
            <button class="cat-btn" onclick="selectCategory('Beverages', this)">☕ Beverages</button>
            <button class="cat-btn" onclick="selectCategory('Snacks', this)">🍟 Snacks</button>
            <button class="cat-btn" onclick="selectCategory('Bakery', this)">🧁 Bakery</button>
        </div>
    </div>

    <!-- Menu Items List -->
    <div class="menu-container" id="menuContainer">
        <div class="empty-state">Loading delicious menu...</div>
    </div>

    <!-- Bottom Cart Floating Bar -->
    <div class="bottom-cart" id="bottomCart">
        <div class="cart-summary">
            <h4><span id="cartCountBadge">0</span> Items &bull; ₹<span id="cartTotalBadge">0.00</span></h4>
            <p>Table {{table}} &bull; GST Extra</p>
        </div>
        <button class="btn-view-order" onclick="openCartModal()">
            <span>View Order</span>
            <span>➔</span>
        </button>
    </div>

    <!-- Order Drawer / Modal -->
    <div class="modal-overlay" id="cartModal">
        <div class="modal-sheet">
            <div class="modal-header">
                <div class="modal-title">🛒 Your Order (Table {{table}})</div>
                <button class="btn-close" onclick="closeCartModal()">&times;</button>
            </div>

            <div class="order-lines-list" id="cartLinesContainer">
                <!-- Lines populated via JS -->
            </div>

            <div class="form-group">
                <label>Special Instructions (रसोई के लिए निर्देश):</label>
                <input type="text" id="orderNotes" placeholder="e.g. Less spicy, extra cheese, no onion">
            </div>

            <div style="display: flex; gap: 10px;">
                <div class="form-group" style="flex: 1;">
                    <label>Your Name (नाम):</label>
                    <input type="text" id="custName" placeholder="e.g. Rahul Sharma">
                </div>
                <div class="form-group" style="flex: 1;">
                    <label>Phone (मोबाइल):</label>
                    <input type="tel" id="custPhone" placeholder="10-digit number">
                </div>
            </div>

            <div class="bill-calc">
                <div class="calc-row"><span>Item Subtotal:</span><span>₹<span id="sheetSubtotal">0.00</span></span></div>
                <div class="calc-row"><span>GST (5%):</span><span>₹<span id="sheetTax">0.00</span></span></div>
                <div class="calc-row total"><span>Grand Total:</span><span>₹<span id="sheetTotal">0.00</span></span></div>
            </div>

            <button class="btn-place-order" id="btnPlaceOrder" onclick="placeOrder()">
                🚀 Place Order to Kitchen (ऑर्डर भेजें)
            </button>
        </div>
    </div>

    <!-- Live Bill & UPI Payment Modal -->
    <div class="modal-overlay" id="billModal">
        <div class="modal-sheet">
            <div class="modal-header">
                <div class="modal-title">💳 Live Table Bill (Table {{table}})</div>
                <button class="btn-close" onclick="closeBillModal()">&times;</button>
            </div>

            <div id="billContent">
                <div class="empty-state">Checking live table bill...</div>
            </div>
        </div>
    </div>

    <script>
        const tableNumber = "{{table}}";
        let allProducts = [];
        let currentCategory = 'All';
        let cart = {}; // name -> { name, price, quantity, icon }

        async function init() {
            try {
                const res = await fetch('/api/menu');
                allProducts = await res.json();
                renderMenu();
            } catch (err) {
                document.getElementById('menuContainer').innerHTML = 
                    '<div class="empty-state">⚠️ Failed to load menu. Check network connection.</div>';
            }
        }

        function renderMenu() {
            const query = (document.getElementById('searchInput').value || '').trim().toLowerCase();
            const container = document.getElementById('menuContainer');

            const filtered = allProducts.filter(p => {
                const matchCat = (currentCategory === 'All') || (p.category.toLowerCase() === currentCategory.toLowerCase());
                const matchSearch = !query || p.name.toLowerCase().includes(query) || p.category.toLowerCase().includes(query);
                return matchCat && matchSearch;
            });

            if (filtered.length === 0) {
                container.innerHTML = '<div class="empty-state">No matching food items found.</div>';
                return;
            }

            container.innerHTML = filtered.map(item => {
                const qty = cart[item.name]?.quantity || 0;
                const vegClass = item.isVeg ? 'veg' : 'non-veg';
                const vegText = item.isVeg ? '🟢 VEG' : '🔴 NON-VEG';
                const icon = item.icon || '🍲';

                const buttonHtml = qty > 0 ? `
                    <div class="qty-stepper">
                        <button class="btn-step" onclick="changeQty('${item.name}', -1)">&minus;</button>
                        <span class="qty-val">${qty}</span>
                        <button class="btn-step" onclick="changeQty('${item.name}', 1)">&plus;</button>
                    </div>
                ` : `
                    <button class="btn-add" onclick="changeQty('${item.name}', 1)">+ ADD</button>
                `;

                return `
                    <div class="item-card">
                        <div class="item-info">
                            <span class="veg-badge ${vegClass}">${vegText}</span>
                            <div class="item-name">${item.name}</div>
                            <div class="item-category">${item.category}</div>
                            <div class="item-price">₹${item.price.toFixed(2)}</div>
                        </div>
                        <div class="item-action">
                            <div class="item-icon">${icon}</div>
                            ${buttonHtml}
                        </div>
                    </div>
                `;
            }).join('');
        }

        function filterMenu() {
            renderMenu();
        }

        function selectCategory(cat, btn) {
            currentCategory = cat;
            document.querySelectorAll('.cat-btn').forEach(b => b.classList.remove('active'));
            btn.classList.add('active');
            renderMenu();
        }

        function changeQty(name, delta) {
            const product = allProducts.find(p => p.name === name);
            if (!product) return;

            if (!cart[name]) {
                cart[name] = { name: product.name, price: product.price, quantity: 0, icon: product.icon || '🍲' };
            }

            cart[name].quantity += delta;
            if (cart[name].quantity <= 0) {
                delete cart[name];
            }

            updateCartUI();
            renderMenu();
        }

        function updateCartUI() {
            let count = 0;
            let subtotal = 0;

            for (const k in cart) {
                count += cart[k].quantity;
                subtotal += cart[k].price * cart[k].quantity;
            }

            const tax = Math.round(subtotal * 0.05 * 100) / 100;
            const total = subtotal + tax;

            document.getElementById('cartCountBadge').innerText = count;
            document.getElementById('cartTotalBadge').innerText = total.toFixed(2);

            const bottomCart = document.getElementById('bottomCart');
            if (count > 0) {
                bottomCart.classList.add('visible');
            } else {
                bottomCart.classList.remove('visible');
            }

            document.getElementById('sheetSubtotal').innerText = subtotal.toFixed(2);
            document.getElementById('sheetTax').innerText = tax.toFixed(2);
            document.getElementById('sheetTotal').innerText = total.toFixed(2);
        }

        function openCartModal() {
            const list = document.getElementById('cartLinesContainer');
            const items = Object.values(cart);

            if (items.length === 0) return;

            list.innerHTML = items.map(i => `
                <div class="order-row">
                    <div>
                        <strong>${i.name}</strong><br>
                        <span style="color: #94a3b8; font-size: 12px;">₹${i.price.toFixed(2)} &times; ${i.quantity}</span>
                    </div>
                    <div style="font-weight: 700; color: #fcd34d;">₹${(i.price * i.quantity).toFixed(2)}</div>
                </div>
            `).join('');

            document.getElementById('cartModal').classList.add('active');
        }

        function closeCartModal() {
            document.getElementById('cartModal').classList.remove('active');
        }

        async function placeOrder() {
            const items = Object.values(cart);
            if (items.length === 0) return;

            const btn = document.getElementById('btnPlaceOrder');
            btn.disabled = true;
            btn.innerText = '⏳ Sending to Kitchen...';

            const payload = {
                tableNumber: tableNumber,
                customerName: document.getElementById('custName').value.trim(),
                customerPhone: document.getElementById('custPhone').value.trim(),
                notes: document.getElementById('orderNotes').value.trim(),
                items: items.map(i => ({ name: i.name, price: i.price, quantity: i.quantity }))
            };

            try {
                const res = await fetch('/api/menu/order', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(payload)
                });

                const data = await res.json();
                if (data.success) {
                    cart = {};
                    updateCartUI();
                    closeCartModal();
                    openBillModal();
                } else {
                    alert('Order Error: ' + (data.error || 'Could not place order.'));
                }
            } catch (err) {
                alert('Connection error. Please check if POS server is online.');
            } finally {
                btn.disabled = false;
                btn.innerText = '🚀 Place Order to Kitchen (ऑर्डर भेजें)';
            }
        }

        async function openBillModal() {
            const modal = document.getElementById('billModal');
            modal.classList.add('active');
            const content = document.getElementById('billContent');
            content.innerHTML = '<div class="empty-state">⏳ Loading live bill...</div>';

            try {
                const res = await fetch('/api/menu/bill/' + encodeURIComponent(tableNumber));
                if (!res.ok) {
                    content.innerHTML = '<div class="empty-state">No active bill for Table ' + tableNumber + '. Please order some food!</div>';
                    return;
                }
                const bill = await res.json();

                if (bill.items.length === 0 && bill.grandTotal === 0) {
                    content.innerHTML = '<div class="empty-state">No active bill for Table ' + tableNumber + '. Add food items and order!</div>';
                    return;
                }

                if (bill.isPaid) {
                    content.innerHTML = `
                        <div style="text-align: center; padding: 20px;">
                            <div style="font-size: 50px;">🎉</div>
                            <h3 style="color: #10b981; margin: 10px 0;">BILL PAID!</h3>
                            <p style="color: #94a3b8; font-size: 13px;">Payment received for Table ${tableNumber}. Thank you for dining with us!</p>
                        </div>
                    `;
                    return;
                }

                const qrSrc = bill.upiQrBase64 ? 'data:image/png;base64,' + bill.upiQrBase64 : '';

                content.innerHTML = `
                    <div style="background: #0f172a; padding: 12px; border-radius: 12px; margin-bottom: 12px;">
                        <div style="display: flex; justify-content: space-between; font-size: 13px; font-weight: bold; color: #38bdf8; margin-bottom: 8px;">
                            <span>Active Order: ${bill.items.length} item(s)</span>
                            <span>Status: Kitchen Preparing</span>
                        </div>
                        ${bill.items.map(i => `
                            <div class="order-row">
                                <span>${i.name} &times; ${i.quantity}</span>
                                <span>₹${(i.price * i.quantity).toFixed(2)}</span>
                            </div>
                        `).join('')}
                    </div>

                    <div class="bill-calc">
                        <div class="calc-row"><span>Subtotal:</span><span>₹${bill.subtotal.toFixed(2)}</span></div>
                        <div class="calc-row"><span>GST (5%):</span><span>₹${bill.totalTax.toFixed(2)}</span></div>
                        <div class="calc-row total"><span>Total to Pay:</span><span>₹${bill.grandTotal.toFixed(2)}</span></div>
                    </div>

                    <div style="text-align: center; margin: 14px 0 6px;">
                        <p style="font-size: 12px; font-weight: 700; color: #f59e0b;">📱 SCAN QR WITH ANY UPI APP TO PAY</p>
                    </div>

                    <div class="qr-card">
                        ${qrSrc ? `<img src="${qrSrc}" alt="UPI QR">` : '<p>Generating QR...</p>'}
                        <p style="color: #334155; font-size: 11px; margin-top: 6px; font-weight: bold;">GPay &bull; PhonePe &bull; Paytm &bull; BHIM</p>
                    </div>

                    <div class="upi-apps-grid">
                        <a href="${bill.upiPaymentString || '#'}" class="btn-upi-app" style="background: #5f259f;">
                            <span>🟣</span> PhonePe
                        </a>
                        <a href="${bill.upiPaymentString || '#'}" class="btn-upi-app" style="background: #1a73e8;">
                            <span>🔵</span> Google Pay
                        </a>
                        <a href="${bill.upiPaymentString || '#'}" class="btn-upi-app" style="background: #00b9f5;">
                            <span>🔷</span> Paytm
                        </a>
                        <a href="${bill.upiPaymentString || '#'}" class="btn-upi-app" style="background: #ea580c;">
                            <span>⚡</span> Any UPI App
                        </a>
                    </div>

                    <button class="btn-confirm-paid" onclick="confirmPayment()">
                        ✅ I Have Paid (पेमेंट पूरा हुआ)
                    </button>
                `;
            } catch (err) {
                content.innerHTML = '<div class="empty-state">Error loading bill. Please try again.</div>';
            }
        }

        function closeBillModal() {
            document.getElementById('billModal').classList.remove('active');
        }

        async function confirmPayment() {
            if (!confirm('Kya aapne UPI se ₹ payment successfully kar diya hai?')) return;

            try {
                const res = await fetch('/api/menu/pay/' + encodeURIComponent(tableNumber), { method: 'POST' });
                const data = await res.json();
                if (data.success) {
                    alert('🎉 Payment Successfully Recorded! Thank you.');
                    openBillModal();
                }
            } catch (err) {
                alert('Connection error.');
            }
        }

        init();
    </script>
</body>
</html>
""";
    }
}
