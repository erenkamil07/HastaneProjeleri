import { useEffect, useState } from 'react'

/** Küçük hash yönlendirici: #/servis, #/hasta/3, #/uygula/5. Adresteki ?profil= dokunulmadan kalır. */
const oku = () => location.hash.replace(/^#/, '') || '/servis'

export function useRota() {
  const [yol, setYol] = useState(oku)
  useEffect(() => {
    const f = () => setYol(oku())
    addEventListener('hashchange', f)
    return () => removeEventListener('hashchange', f)
  }, [])
  return yol
}

export const git = (yol: string) => { location.hash = yol }
export const geri = () => (history.length > 1 && document.referrer !== location.href ? history.back() : git('/servis'))
