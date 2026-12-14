interface BeaverLogoProps {
  size?: number
  className?: string
}

/** The Media Beaver mascot: a friendly beaver face, drawn as an inline SVG so it scales cleanly. */
export function BeaverLogo({ size = 36, className }: BeaverLogoProps) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 64 64"
      className={className}
      aria-hidden="true"
      focusable="false"
    >
      {/* ears */}
      <circle cx="15" cy="17" r="7.5" fill="#7a4a24" />
      <circle cx="49" cy="17" r="7.5" fill="#7a4a24" />
      <circle cx="15" cy="17" r="4" fill="#c68b59" />
      <circle cx="49" cy="17" r="4" fill="#c68b59" />
      {/* head */}
      <ellipse cx="32" cy="35" rx="24" ry="22" fill="#a0673a" />
      {/* muzzle */}
      <ellipse cx="32" cy="44" rx="13.5" ry="10.5" fill="#e8c39a" />
      {/* cheeks */}
      <ellipse cx="15.5" cy="41" rx="3.8" ry="2.3" fill="#f2a08a" opacity="0.65" />
      <ellipse cx="48.5" cy="41" rx="3.8" ry="2.3" fill="#f2a08a" opacity="0.65" />
      {/* eyes */}
      <circle cx="23" cy="31" r="4.3" fill="#2b1b10" />
      <circle cx="41" cy="31" r="4.3" fill="#2b1b10" />
      <circle cx="24.5" cy="29.4" r="1.5" fill="#fff" />
      <circle cx="42.5" cy="29.4" r="1.5" fill="#fff" />
      {/* nose */}
      <ellipse cx="32" cy="38.5" rx="4.8" ry="3.2" fill="#4a2c1a" />
      <ellipse cx="30.6" cy="37.5" rx="1.4" ry="0.8" fill="#fff" opacity="0.55" />
      {/* mouth */}
      <path d="M27.5 42.5 Q32 46 36.5 42.5" fill="none" stroke="#4a2c1a" strokeWidth="1.4" strokeLinecap="round" />
      {/* buck teeth */}
      <rect x="28.6" y="43.8" width="6.8" height="7" rx="1.4" fill="#fffdf7" stroke="#d6c6ae" strokeWidth="0.8" />
      <line x1="32" y1="44.2" x2="32" y2="50.4" stroke="#d6c6ae" strokeWidth="0.8" />
    </svg>
  )
}
