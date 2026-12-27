const canvas = document.getElementById("pointer-trail");
const context = canvas?.getContext("2d");
const reducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
const finePointer = matchMedia("(any-pointer: fine)");

if (context) {
  const points = [];
  const lifetime = 700;
  let frame = 0;

  function resize() {
    const scale = Math.min(devicePixelRatio || 1, 2);
    canvas.width = innerWidth * scale;
    canvas.height = innerHeight * scale;
    context.setTransform(scale, 0, 0, scale, 0, 0);
    points.length = 0;
  }

  function draw(now) {
    frame = 0;
    while (points.length && now - points[0].time > lifetime) points.shift();
    context.clearRect(0, 0, innerWidth, innerHeight);
    for (let index = 1; index < points.length; index++) {
      const previous = points[index - 1];
      const point = points[index];
      const opacity = Math.max(0, 1 - (now - point.time) / lifetime);
      context.lineWidth = 0.75 + opacity;
      context.strokeStyle = `rgba(240, 240, 240, ${opacity * 0.56})`;
      context.beginPath();
      context.moveTo(previous.x, previous.y);
      context.lineTo(point.x, point.y);
      context.stroke();
      if (index + 4 < points.length && index % 3 === 0) {
        const next = points[index + 4];
        if (Math.hypot(next.x - point.x, next.y - point.y) < 100) {
          context.strokeStyle = `rgba(240, 240, 240, ${opacity * 0.19})`;
          context.beginPath();
          context.moveTo(point.x, point.y);
          context.lineTo(next.x, next.y);
          context.stroke();
        }
      }
    }
    if (points.length && !reducedMotion.matches) frame = requestAnimationFrame(draw);
  }

  addEventListener("pointermove", (event) => {
    if (reducedMotion.matches || !finePointer.matches || event.pointerType !== "mouse") return;
    const { clientX: x, clientY: y } = event;
    const last = points.at(-1);
    if (last && Math.hypot(x - last.x, y - last.y) < 4) return;
    const time = performance.now();
    if (last && time - last.time > 170) points.length = 0;
    points.push({ x, y, time });
    if (points.length > 38) points.shift();
    if (!frame) frame = requestAnimationFrame(draw);
  }, { passive: true });

  reducedMotion.addEventListener("change", resize);
  addEventListener("resize", resize, { passive: true });
  resize();
}
