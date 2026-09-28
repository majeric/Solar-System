// The journal's shared behaviour: target-against-result sliders and enlarging figures. Each entry's live demo is
// written inline in its own page.
(function () {
  // Target against result: <div class="compare"><img (result)><div class="over"><img (target)></div></div>
  document.querySelectorAll(".compare").forEach(function (box) {
    var over = box.querySelector(".over");
    // Tags: data-left names the overlaid (left) image, data-right the one beneath
    [["l", box.dataset.left || "Target"], ["r", box.dataset.right || "Result"]].forEach(function (p) {
      var tag = document.createElement("span");
      tag.className = "tag " + p[0];
      tag.textContent = p[1];
      box.appendChild(tag);
    });
    var handle = document.createElement("div");
    handle.className = "handle";
    box.appendChild(handle);
    function set(x) {
      var r = box.getBoundingClientRect();
      var t = Math.min(1, Math.max(0, (x - r.left) / r.width));
      over.style.clipPath = "inset(0 " + ((1 - t) * 100).toFixed(2) + "% 0 0)";
      handle.style.left = (t * 100).toFixed(2) + "%";
    }
    var dragging = false;
    box.addEventListener("pointerdown", function (e) { dragging = true; box.setPointerCapture(e.pointerId); set(e.clientX); });
    box.addEventListener("pointermove", function (e) { if (dragging) set(e.clientX); });
    box.addEventListener("pointerup", function () { dragging = false; });
    box.addEventListener("pointercancel", function () { dragging = false; });
    box.tabIndex = 0;
    box.setAttribute("role", "slider");
    box.setAttribute("aria-label", "Slide between the target and the result");
    var pos = 0.5;
    box.addEventListener("keydown", function (e) {
      if (e.key !== "ArrowLeft" && e.key !== "ArrowRight") return;
      pos = Math.min(1, Math.max(0, pos + (e.key === "ArrowLeft" ? -0.05 : 0.05)));
      var r = box.getBoundingClientRect();
      set(r.left + pos * r.width);
      e.preventDefault();
    });
  });

  // Click a figure to see it large
  document.querySelectorAll("figure img").forEach(function (img) {
    if (img.closest(".compare")) return;
    img.addEventListener("click", function () {
      var box = document.createElement("div");
      box.className = "lightbox";
      var big = document.createElement("img");
      big.src = img.src;
      big.alt = img.alt;
      box.appendChild(big);
      box.addEventListener("click", function () { box.remove(); });
      document.addEventListener("keydown", function esc(e) {
        if (e.key === "Escape") { box.remove(); document.removeEventListener("keydown", esc); }
      });
      document.body.appendChild(box);
    });
  });
})();
