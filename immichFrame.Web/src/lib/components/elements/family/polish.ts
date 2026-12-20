// Helpers for Polish copy shown on the family frame.

/** Genitive form of a Polish first name, used in "od Oli", "od Marka". */
export function genitive(fullName: string | null | undefined): string {
	const name = (fullName ?? '').trim().split(/\s+/)[0] ?? '';
	if (!name) return '';
	const lower = name.toLowerCase();
	const keepCase = (s: string) => s;

	if (lower.endsWith('a')) {
		const stem = name.slice(0, -1);
		const last = stem.slice(-1).toLowerCase();
		if (last === 'j') return keepCase(stem.slice(0, -1) + 'i'); // Maja -> Mai
		if ('kgli'.includes(last)) return keepCase(stem + 'i'); // Kinga -> Kingi, Ola -> Oli, Maria -> Marii
		return keepCase(stem + 'y'); // Ewa -> Ewy
	}
	if (lower.endsWith('ek')) return name.slice(0, -2) + 'ka'; // Marek -> Marka
	if (lower.endsWith('eł')) return name.slice(0, -2) + 'ła'; // Paweł -> Pawła
	if (lower.endsWith('o') || lower.endsWith('e') || lower.endsWith('i') || lower.endsWith('y')) return name;
	return name + 'a'; // Maksym -> Maksyma, Jan -> Jana
}

/** Polish month name in the nominative, e.g. "sierpień". */
const MONTHS = [
	'styczeń',
	'luty',
	'marzec',
	'kwiecień',
	'maj',
	'czerwiec',
	'lipiec',
	'sierpień',
	'wrzesień',
	'październik',
	'listopad',
	'grudzień'
];

export function monthYear(date: Date): string {
	return `${MONTHS[date.getMonth()]} ${date.getFullYear()}`;
}

/** "−2°" with a real minus sign and no decimals. */
export function temperature(value: number | null | undefined): string {
	if (value === null || value === undefined || Number.isNaN(value)) return '';
	const rounded = Math.round(value);
	return `${rounded < 0 ? '−' : ''}${Math.abs(rounded)}°`;
}

/** "lat" / "lata" for a number of years (2–4 → lata, except 12–14). */
export function lata(n: number): string {
	const d = n % 10;
	const t = n % 100;
	return d >= 2 && d <= 4 && (t < 12 || t > 14) ? 'lata' : 'lat';
}

/** "rok temu", "3 lata temu", "5 lat temu". */
export function yearsAgo(n: number): string {
	if (n <= 0) return 'w tym roku';
	if (n === 1) return 'rok temu';
	return `${n} ${lata(n)} temu`;
}

/** Age with the right word: "1 rok", "27 lat", "63 lata". */
export function age(n: number): string {
	if (n === 1) return '1 rok';
	return `${n} ${lata(n)}`;
}
