// Ілюстрація для сторінки входу: умовна карта Києва з Дніпром і трьома маршрутами від складу.
const routes = [
  { color: '#8ea2ff', line: 'M330 250 L300 190 L235 175 L205 110 L140 95', stops: [[300, 190], [235, 175], [205, 110], [140, 95]] },
  { color: '#ffb35c', line: 'M330 250 L285 285 L215 270 L150 300 L85 260 L70 190', stops: [[285, 285], [215, 270], [150, 300], [85, 260], [70, 190]] },
  { color: '#6fd6c0', line: 'M330 250 L395 225 L430 160 L405 95 L450 60', stops: [[395, 225], [430, 160], [405, 95], [450, 60]] },
];

export function RouteIllustration() {
  return (
    <svg viewBox="0 0 520 360" width="100%" role="img" aria-label="Карта з трьома маршрутами доставки">
      <g stroke="rgba(255,255,255,0.10)" strokeWidth="1.5" fill="none">
        {[40, 90, 140, 190, 240, 290, 340].map((y) => <path key={y} d={`M0 ${y} Q 260 ${y - 24} 520 ${y + 8}`} />)}
        {[50, 110, 170, 230, 290, 350, 410, 470].map((x) => <path key={x} d={`M${x} 0 Q ${x + 18} 180 ${x - 8} 360`} />)}
      </g>
      <path d="M345 -10 C 300 70, 385 120, 350 190 S 300 300, 335 370" fill="none" stroke="rgba(140,180,255,0.28)" strokeWidth="26" strokeLinecap="round" />
      {routes.map((route) => (
        <g key={route.color}>
          <path d={route.line} fill="none" stroke={route.color} strokeWidth="4" strokeLinecap="round" strokeLinejoin="round" />
          {route.stops.map(([x, y], index) => (
            <g key={`${x}-${y}`}>
              <circle cx={x} cy={y} r="12" fill={route.color} stroke="#202a63" strokeWidth="3" />
              <text x={x} y={y + 4} textAnchor="middle" fontSize="11" fontWeight="700" fill="#202a63">{index + 1}</text>
            </g>
          ))}
        </g>
      ))}
      <rect x="314" y="234" width="32" height="32" rx="8" fill="#fff" />
      <path d="M321 257v-9l9-5 9 5v9M326 257v-6h8v6" fill="none" stroke="#202a63" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}
