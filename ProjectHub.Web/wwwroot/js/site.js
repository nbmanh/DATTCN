(function () {

    var tokenMeta = document.querySelector('meta[name="request-verification-token"]');

    var token = tokenMeta ? tokenMeta.getAttribute("content") : "";



    function createIcon(symbol, className) {

        var svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");

        var use = document.createElementNS("http://www.w3.org/2000/svg", "use");

        svg.setAttribute("class", className);

        svg.setAttribute("aria-hidden", "true");

        svg.setAttribute("focusable", "false");

        use.setAttribute("href", "#icon-" + symbol);

        svg.appendChild(use);

        return svg;

    }



    function actionIcon(text) {

        var label = text.toLocaleLowerCase("vi-VN").replace(/\s+/g, " ").trim();

        var rules = [

            [/đăng nhập|vào hệ thống/, "login"],

            [/hiện mật khẩu|ẩn mật khẩu/, "eye"],

            [/quay lại|trở về|quay về/, "arrow"],

            [/hủy|huỷ|đóng|bỏ qua/, "close"],

            [/từ chối|không chấp thuận/, "close"],

            [/xóa|xoá|gỡ bỏ/, "trash"],

            [/sửa|chỉnh sửa|biên tập/, "edit"],

            [/in \/ lưu thành pdf|in phiếu|in thư|\bin\b/, "printer"],

            [/lưu|cập nhật|hoàn thành/, "save"],

            [/tìm kiếm|tra cứu/, "search"],

            [/^lọc\b|lọc theo/, "filter"],

            [/xuất|tải xuống|tải tệp/, "download"],

            [/tự phân công|phân công|ghép tự động/, "arrows"],

            [/đăng ký|xác nhận|duyệt|công bố|phê duyệt|đồng ý|đánh dấu đã đọc/, "check"],

            [/nộp|gửi|ứng tuyển|trả lời/, "send"],

            [/^\+?\s*(tạo|thêm|đăng|phát hành)|tạo mới|thêm mới/, "plus"],

            [/nhập mã|mã mời|tham gia nhóm/, "key"],

            [/xem|mở|chi tiết|danh sách/, "eye"]

        ];

        for (var i = 0; i < rules.length; i++) {

            if (rules[i][0].test(label)) return rules[i][1];

        }

        return null;

    }



    function headingIcon(text) {

        var label = text.toLocaleLowerCase("vi-VN");

        if (/đăng nhập|mật khẩu|truy cập/.test(label)) return "lock";

        if (/thực tập|doanh nghiệp|vị trí tuyển/.test(label)) return "briefcase";

        if (/điểm|đánh giá|phúc khảo|rubric/.test(label)) return "award";

        if (/đề tài/.test(label)) return "lightbulb";

        if (/nguyện vọng|ưu tiên/.test(label)) return "list-check";

        if (/ghép|phân công/.test(label)) return "target";

        if (/bài nộp|nộp bài|tiến độ/.test(label)) return "upload";

        if (/mốc|hạn nộp/.test(label)) return "clock";

        if (/lịch|đợt đồ án|học kỳ/.test(label)) return "calendar";

        if (/thông báo|trao đổi|tin nhắn/.test(label)) return "message";

        if (/nhóm|thành viên|người dùng|sinh viên|giảng viên/.test(label)) return "users";

        if (/báo cáo|thống kê/.test(label)) return "chart";

        if (/hồ sơ|tài khoản/.test(label)) return "user";

        if (/tổng quan|trang cá nhân/.test(label)) return "grid";

        if (/nhật ký|tiêu chí|tệp|phiếu/.test(label)) return "file";

        return "grid";

    }



    document.querySelectorAll(".page-content h1, .page-content h2, .public-page h1, .public-page h2").forEach(function (heading) {

        if (heading.querySelector("svg")) return;

        heading.prepend(createIcon(headingIcon(heading.textContent), "page-heading-icon"));

    });



    document.querySelectorAll(".primary-button, .button-primary, .button-secondary, .outline-button, .light-button, .danger-button, .text-danger-button, .text-button, .btn, .show-password").forEach(function (control) {

        if (control.querySelector("svg")) return;

        var label = control.getAttribute("aria-label") || control.getAttribute("title") || control.textContent;

        var symbol = actionIcon(label);

        if (!symbol) return;

        var icon = createIcon(symbol, "action-icon");

        if (symbol === "arrow" && /quay lại|trở về|quay về/i.test(label)) icon.classList.add("is-reversed");

        control.prepend(icon);

        var textWalker = document.createTreeWalker(control, NodeFilter.SHOW_TEXT);

        var firstText = textWalker.nextNode();

        if (firstText && symbol === "plus") firstText.nodeValue = firstText.nodeValue.replace(/^\s*\+\s*/, "");

        if (firstText && symbol === "arrow" && /quay lại|trở về|quay về/i.test(label)) firstText.nodeValue = firstText.nodeValue.replace(/^\s*←\s*/, "");

    });



    document.querySelectorAll(".tab-btn").forEach(function (tab) {

        if (tab.querySelector("svg")) return;

        var label = tab.textContent.toLocaleLowerCase("vi-VN");

        var symbol = /doanh nghiệp/.test(label) ? "briefcase" : /quản trị/.test(label) ? "lock" : /giảng viên|sinh viên/.test(label) ? "user" : "users";

        tab.prepend(createIcon(symbol, "action-icon"));

    });



    document.querySelectorAll(".account-demo-button").forEach(function (button) {

        if (button.querySelector("svg")) return;

        var label = button.textContent.toLocaleLowerCase("vi-VN");

        var symbol = /giảng viên/.test(label) ? "user" : /doanh nghiệp/.test(label) ? "briefcase" : /quản trị|admin/.test(label) ? "lock" : "users";

        button.prepend(createIcon(symbol, "action-icon"));

    });



    var sidebarMenu = document.getElementById("sidebar-links");

    if (sidebarMenu && window.bootstrap && window.bootstrap.Collapse) {

        function closeSidebarMenu() {

            if (window.matchMedia("(max-width: 991.98px)").matches) {

                window.bootstrap.Collapse.getOrCreateInstance(sidebarMenu).hide();

            }

        }



        sidebarMenu.querySelectorAll("a").forEach(function (link) {

            link.addEventListener("click", closeSidebarMenu);

        });

        document.addEventListener("keydown", function (event) {

            if (event.key === "Escape") closeSidebarMenu();

        });

    }



    document.querySelectorAll(".enterprise-work-nav a[href^='#']").forEach(function (link) {

        link.addEventListener("click", function () {

            var target = document.querySelector(link.getAttribute("href"));

            if (target && target.tagName === "DETAILS") target.open = true;

        });

    });



    document.querySelectorAll("[data-password-toggle]").forEach(function (button) {

        var password = document.getElementById(button.getAttribute("aria-controls"));

        if (!password) return;



        button.addEventListener("click", function () {

            var visible = password.type === "password";

            password.type = visible ? "text" : "password";

            button.setAttribute("aria-pressed", visible ? "true" : "false");

            button.setAttribute("aria-label", visible ? "Ẩn mật khẩu" : "Hiện mật khẩu");

        });

    });



    document.addEventListener("click", function (event) {

        var button = event.target.closest(".primary-button, .outline-button, .light-button");

        if (!button || button.disabled || button.getAttribute("aria-disabled") === "true") return;



        var bounds = button.getBoundingClientRect();

        var diameter = Math.max(bounds.width, bounds.height) * 1.7;

        var ripple = document.createElement("span");

        ripple.className = "ui-ripple";

        ripple.style.width = diameter + "px";

        ripple.style.height = diameter + "px";

        var pointerX = event.detail === 0 ? bounds.width / 2 : event.clientX - bounds.left;

        var pointerY = event.detail === 0 ? bounds.height / 2 : event.clientY - bounds.top;

        ripple.style.left = (pointerX - diameter / 2) + "px";

        ripple.style.top = (pointerY - diameter / 2) + "px";

        button.appendChild(ripple);

        ripple.addEventListener("animationend", function () { ripple.remove(); }, { once: true });

        window.setTimeout(function () { if (ripple.isConnected) ripple.remove(); }, 800);

    });



    document.querySelectorAll("[data-upload-zone]").forEach(function (zone) {

        var input = zone.querySelector("[data-upload-input]");

        var fileName = zone.querySelector("[data-file-name]");

        if (!input || !fileName) return;



        function showFile(file) {

            if (!file) {

                fileName.textContent = "Chưa chọn tệp";

                zone.classList.remove("has-file", "is-too-large");

                input.removeAttribute("aria-invalid");

                return;

            }



            var megabytes = file.size / (1024 * 1024);

            fileName.textContent = file.name + " · " + (megabytes < 1 ? Math.max(1, Math.round(file.size / 1024)) + " KB" : megabytes.toFixed(1) + " MB") + (file.size > 10 * 1024 * 1024 ? " — vượt mức 10 MB" : "");

            zone.classList.add("has-file");

            zone.classList.toggle("is-too-large", file.size > 10 * 1024 * 1024);

            if (file.size > 10 * 1024 * 1024) input.setAttribute("aria-invalid", "true");

            else input.removeAttribute("aria-invalid");

        }



        input.addEventListener("change", function () { showFile(input.files && input.files[0]); });

        zone.addEventListener("dragenter", function (event) {

            event.preventDefault();

            zone.classList.add("is-dragging");

        });

        zone.addEventListener("dragover", function (event) { event.preventDefault(); });

        zone.addEventListener("dragleave", function (event) {

            if (!zone.contains(event.relatedTarget)) zone.classList.remove("is-dragging");

        });

        zone.addEventListener("drop", function (event) {

            event.preventDefault();

            zone.classList.remove("is-dragging");

            var file = event.dataTransfer && event.dataTransfer.files[0];

            if (!file) return;



            if (!/\.(pdf|doc|docx|zip)$/i.test(file.name)) {

                showToast("Vui lòng chọn tệp PDF, Word hoặc ZIP.", false);

                return;

            }



            try {

                var transfer = new DataTransfer();

                transfer.items.add(file);

                input.files = transfer.files;

                showFile(file);

            } catch (_) {

                showToast("Trình duyệt không hỗ trợ kéo-thả tệp. Hãy bấm để chọn tệp.", false);

            }

        });

    });



    var loginCard = document.querySelector(".login-card");

    if (loginCard && Array.prototype.some.call(loginCard.querySelectorAll(".validation-summary, .field-error"), function (message) {

        return message.textContent.trim().length > 0;

    })) {

        loginCard.classList.add("has-login-error");

    }



    document.querySelectorAll(".js-register-topic").forEach(function (button) {

        button.addEventListener("click", function () {

            var topicId = button.getAttribute("data-id");

            var url = button.getAttribute("data-url");

            button.disabled = true;

            button.classList.add("is-loading");

            button.setAttribute("aria-busy", "true");

            fetch(url, {

                method: "POST",

                headers: {

                    "RequestVerificationToken": token,

                    "X-Requested-With": "XMLHttpRequest",

                    "Content-Type": "application/x-www-form-urlencoded"

                },

                body: "id=" + encodeURIComponent(topicId)

            })

                .then(function (response) { return response.json(); })

                .then(function (data) {

                    showToast(data.message, data.ok);

                    if (data.ok) {

                        var card = button.closest(".topic-card");

                        var cap = card ? card.querySelector(".js-capacity, .js-capacity-label") : null;

                        if (cap) cap.textContent = data.current + " / " + data.max + " nhóm";

                        var bar = card ? card.querySelector(".js-capacity-bar") : null;

                        if (bar && data.max > 0) {

                            var pct = Math.min(100, Math.round((data.current / data.max) * 100));

                            bar.style.width = pct + "%";

                            bar.style.background = pct >= 100 ? "#e53e3e" : pct >= 50 ? "#dd6b20" : "#38a169";

                        }

                        button.classList.remove("is-loading");

                        button.removeAttribute("aria-busy");

                        button.classList.add("is-registered");

                        button.replaceChildren(createIcon("check", "action-icon"), document.createTextNode("Đã đăng ký"));

                        // Disable other register buttons since this student/team now has a topic

                        document.querySelectorAll(".js-register-topic").forEach(function (otherBtn) {

                            if (otherBtn !== button) {

                                var note = document.createElement("span");

                                note.className = "muted";

                                note.style.fontSize = "0.88em";

                                note.textContent = "Nhóm bạn đã đăng ký đề tài";

                                otherBtn.parentNode.replaceChild(note, otherBtn);

                            }

                        });

                    } else {

                        button.disabled = false;

                        button.classList.remove("is-loading");

                        button.removeAttribute("aria-busy");

                    }

                })

                .catch(function () {

                    showToast("Không gửi được yêu cầu. Vui lòng thử lại.", false);

                    button.disabled = false;

                    button.classList.remove("is-loading");

                    button.removeAttribute("aria-busy");

                });

        });

    });



    // Auto-poll topic capacities for real-time competition updates

    var capacityLabels = document.querySelectorAll(".js-capacity-label[data-id]");

    if (capacityLabels.length > 0) {

        var topicIds = [];

        capacityLabels.forEach(function (el) {

            var tid = el.getAttribute("data-id");

            if (tid && topicIds.indexOf(tid) === -1) topicIds.push(tid);

        });

        if (topicIds.length > 0) {

            setInterval(function () {

                var query = topicIds.map(function (id) { return "ids=" + encodeURIComponent(id); }).join("&");

                fetch("/Student/Topics/Capacities?" + query, {

                    headers: { "X-Requested-With": "XMLHttpRequest" }

                })

                    .then(function (res) { return res.ok ? res.json() : null; })

                    .then(function (items) {

                        if (!Array.isArray(items)) return;

                        items.forEach(function (item) {

                            var labels = document.querySelectorAll('.js-capacity-label[data-id="' + item.id + '"]');

                            var bars = document.querySelectorAll('.js-capacity-bar[data-id="' + item.id + '"]');

                            labels.forEach(function (lbl) {

                                lbl.textContent = item.current + " / " + item.max + " nhóm";

                            });

                            bars.forEach(function (bar) {

                                if (item.max > 0) {

                                    var pct = Math.min(100, Math.round((item.current / item.max) * 100));

                                    bar.style.width = pct + "%";

                                    bar.style.background = pct >= 100 ? "#e53e3e" : pct >= 50 ? "#dd6b20" : "#38a169";

                                }

                            });

                            if (item.current >= item.max) {

                                document.querySelectorAll('.js-register-topic[data-id="' + item.id + '"]').forEach(function (btn) {

                                    var fullSpan = document.createElement("span");

                                    fullSpan.className = "status-pill status-closed";

                                    fullSpan.textContent = "Đã đầy";

                                    btn.parentNode.replaceChild(fullSpan, btn);

                                });

                            }

                        });

                    })

                    .catch(function () {});

            }, 10000);

        }

    }



    function showToast(message, ok) {

        var host = document.getElementById("toast-host");

        if (!host) {

            host = document.createElement("div");

            host.id = "toast-host";

            host.setAttribute("aria-live", "polite");

            host.setAttribute("aria-relevant", "additions");

            document.body.appendChild(host);

        }

        var item = document.createElement("div");

        item.className = "toast-item " + (ok ? "toast-ok" : "toast-err");

        item.setAttribute("role", ok ? "status" : "alert");

        item.textContent = message;

        host.appendChild(item);

        setTimeout(function () {

            item.classList.add("toast-exit");

            setTimeout(function () { item.remove(); }, 240);

        }, 3800);

    }



    // Global Anti-Double-Click / Network Lag Protection

    document.addEventListener("submit", function (e) {

        var form = e.target;

        if (!form || form.tagName !== "FORM") return;



        // Skip forms marked with data-allow-multi-submit

        if (form.hasAttribute("data-allow-multi-submit")) return;



        // Check if form is already submitting

        if (form.getAttribute("data-submitting") === "true") {

            e.preventDefault();

            e.stopImmediatePropagation();

            return false;

        }



        // Validate HTML5 validation if available

        if (typeof form.checkValidity === "function" && !form.checkValidity()) {

            return;

        }



        // Mark as submitting

        form.setAttribute("data-submitting", "true");



        // Disable submit buttons to prevent double click

        var submitButtons = form.querySelectorAll('button[type="submit"], input[type="submit"]');

        submitButtons.forEach(function (btn) {

            btn.classList.add("is-submitting");

            btn.style.pointerEvents = "none";

            btn.style.opacity = "0.7";

        });



        // Safety timeout to unlock after 8 seconds in case server is slow or navigation cancelled

        setTimeout(function () {

            form.removeAttribute("data-submitting");

            submitButtons.forEach(function (btn) {

                btn.classList.remove("is-submitting");

                btn.style.pointerEvents = "";

                btn.style.opacity = "";

            });

        }, 8000);

    }, true);



    // Reset submitting lock when page is restored from cache

    window.addEventListener("pageshow", function () {

        document.querySelectorAll("form[data-submitting]").forEach(function (form) {

            form.removeAttribute("data-submitting");

            form.querySelectorAll('button[type="submit"], input[type="submit"]').forEach(function (btn) {

                btn.classList.remove("is-submitting");

                btn.style.pointerEvents = "";

                btn.style.opacity = "";

            });

        });

    });

})();



    // Smooth scroll to top button
    function initScrollToTop() {
        var btnScroll = document.getElementById("btnScrollToTop");
        if (btnScroll) {
            window.addEventListener("scroll", function () {
                if (window.scrollY > 250) {
                    btnScroll.classList.add("visible");
                } else {
                    btnScroll.classList.remove("visible");
                }
            }, { passive: true });
            btnScroll.addEventListener("click", function () {
                window.scrollTo({ top: 0, behavior: "smooth" });
            });
        }
    }
    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initScrollToTop);
    } else {
        initScrollToTop();
    }
