(() => {
  const canvas = document.querySelector("#key-model");
  const context = canvas?.getContext("2d");
  if (!context) return;

  const mesh = [];
  const thickness = 0.09;
  const at = ([x, y], z) => [x, y, z];
  const face = (points, shade) => mesh.push({ points, shade });
  function extrude(contour, shade) {
    face(contour.map(point => at(point, thickness)), shade);
    face([...contour].reverse().map(point => at(point, -thickness)), shade - 20);
    for (let i = 0; i < contour.length; i++) {
      const a = contour[i], b = contour[(i + 1) % contour.length];
      face([at(a, -thickness), at(b, -thickness), at(b, thickness), at(a, thickness)], shade - 55);
    }
  }

  const ring = (angle, radius) => [-0.77 + Math.cos(angle) * radius, Math.sin(angle) * radius];
  for (let i = 0; i < 40; i++) {
    const start = i * Math.PI / 20, end = (i + 1) * Math.PI / 20;
    const a = ring(start, .46), b = ring(end, .46);
    const c = ring(end, .24), d = ring(start, .24);
    face([at(a, thickness), at(b, thickness), at(c, thickness), at(d, thickness)], 188);
    face([at(d, -thickness), at(c, -thickness), at(b, -thickness), at(a, -thickness)], 168);
    face([at(a, -thickness), at(b, -thickness), at(b, thickness), at(a, thickness)], 142);
    face([at(c, -thickness), at(d, -thickness), at(d, thickness), at(c, thickness)], 129);
  }
  extrude([
    [-.38, -.12], [.25, -.12], [.25, -.27], [.43, -.27], [.43, -.17],
    [.58, -.17], [.58, -.31], [.76, -.31], [.76, -.18], [.92, -.18],
    [.92, -.29], [1.1, -.29], [1.23, -.09], [1.23, .065], [1.1, .13], [-.38, .13]
  ], 183);

  const initial = { yaw: -.37, pitch: .33 };
  let yaw = initial.yaw;
  let pitch = initial.pitch;
  let drag = null;
  let frame = 0;

  function requestDraw() {
    if (!frame) frame = requestAnimationFrame(draw);
  }

  function draw() {
    frame = 0;
    const ratio = Math.min(devicePixelRatio || 1, 2);
    const width = Math.max(1, Math.round(canvas.clientWidth * ratio));
    const height = Math.max(1, Math.round(canvas.clientHeight * ratio));
    if (canvas.width !== width || canvas.height !== height) {
      canvas.width = width;
      canvas.height = height;
    }
    context.clearRect(0, 0, width, height);
    const scale = Math.min(width / 3.3, height / 2.2);
    const sy = Math.sin(yaw), cy = Math.cos(yaw), sp = Math.sin(pitch), cp = Math.cos(pitch);
    const ct = Math.cos(.28), st = Math.sin(.28);
    const rotate = ([x, y, z]) => {
      const rx = cy * x + sy * z;
      const rz = cy * z - sy * x;
      const ry = cp * y - sp * rz;
      return [rx * ct - ry * st, rx * st + ry * ct, sp * y + cp * rz];
    };
    const ordered = mesh.map(({ points, shade }) => {
      const rotated = points.map(rotate);
      return { points: rotated, shade, depth: rotated.reduce((sum, point) => sum + point[2], 0) / rotated.length };
    }).sort((a, b) => a.depth - b.depth);
    for (const { points, shade } of ordered) {
      const normal = [0, 0, 0];
      for (let i = 0; i < points.length; i++) {
        const [ax, ay, az] = points[i];
        const [bx, by, bz] = points[(i + 1) % points.length];
        normal[0] += ay * bz - az * by;
        normal[1] += az * bx - ax * bz;
        normal[2] += ax * by - ay * bx;
      }
      if (normal[2] < 0) continue;
      const lit = (-normal[0] * .32 + normal[1] * .5 + normal[2] * .62) / (Math.hypot(...normal) || 1);
      const gray = Math.max(38, Math.min(246, Math.round(shade + 55 * lit)));
      context.beginPath();
      points.forEach(([x, y, z], index) => {
        const perspective = 4 / (4 - z);
        const px = width / 2 + x * scale * perspective;
        const py = height / 2 - y * scale * perspective;
        if (index === 0) context.moveTo(px, py);
        else context.lineTo(px, py);
      });
      context.closePath();
      context.fillStyle = `rgb(${gray} ${gray} ${gray})`;
      context.strokeStyle = context.fillStyle;
      context.lineWidth = ratio * .55;
      context.fill();
      context.stroke();
    }
  }

  const clampPitch = (value) => Math.max(-1.35, Math.min(1.35, value));
  canvas.addEventListener("pointerdown", (event) => {
    if (event.button !== 0 || drag) return;
    drag = { id: event.pointerId, x: event.clientX, y: event.clientY };
    canvas.focus();
    canvas.setPointerCapture(drag.id);
    canvas.classList.add("dragging");
  });
  canvas.addEventListener("pointermove", (event) => {
    if (!drag || event.pointerId !== drag.id) return;
    yaw += (event.clientX - drag.x) * .014;
    pitch = clampPitch(pitch + (event.clientY - drag.y) * .014);
    drag.x = event.clientX;
    drag.y = event.clientY;
    requestDraw();
  });
  canvas.addEventListener("lostpointercapture", () => {
    drag = null;
    canvas.classList.remove("dragging");
  });
  canvas.addEventListener("keydown", (event) => {
    if (event.key === "ArrowLeft") yaw -= .18;
    else if (event.key === "ArrowRight") yaw += .18;
    else if (event.key === "ArrowUp") pitch = clampPitch(pitch - .18);
    else if (event.key === "ArrowDown") pitch = clampPitch(pitch + .18);
    else return;
    event.preventDefault();
    requestDraw();
  });
  document.querySelector("#key-reset").addEventListener("click", () => {
    yaw = initial.yaw;
    pitch = initial.pitch;
    requestDraw();
  });

  canvas.hidden = false;
  document.querySelector("#key-fallback").setAttribute("hidden", "");
  document.querySelector("#key-tools").hidden = false;
  new ResizeObserver(requestDraw).observe(canvas);
  requestDraw();
})();
