/** What to call this device in Settings, from what its browser says: "iPad", "Android tablet". */
export function deviceName({ userAgent, maxTouchPoints }: Pick<Navigator, 'userAgent' | 'maxTouchPoints'>): string {
  if (/iPhone/.test(userAgent)) return 'iPhone';
  // An iPad asks for the pages of a Mac. No Mac has a touch screen.
  if (/iPad/.test(userAgent) || (/Macintosh/.test(userAgent) && maxTouchPoints > 1)) return 'iPad';
  if (/Android/.test(userAgent)) return /Mobile/.test(userAgent) ? 'Android phone' : 'Android tablet';
  if (/Windows/.test(userAgent)) return 'Windows tablet';
  return 'Tablet';
}
