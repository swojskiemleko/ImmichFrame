<script lang="ts">
	import * as api from '$lib/index';
	import { onMount } from 'svelte';
	import { format } from 'date-fns';
	import { pl } from 'date-fns/locale';
	import { thumbHashToAverageRGBA } from 'thumbhash';
	import { configStore } from '$lib/stores/config.store';
	import { clientIdentifierStore } from '$lib/stores/persist.store';
	import { genitive, monthYear, temperature, yearsAgo, age } from './polish';
	import '@fontsource/young-serif';

	interface Props {
		asset: api.AssetResponseDto | undefined;
	}

	let { asset }: Props = $props();

	type Owner = { name: string; hasAvatar: boolean };
	const owners = new Map<string, Promise<Owner | null>>();

	let now = $state(new Date());
	let weather = $state<api.IWeather | null>(null);
	let owner = $state<Owner | null>(null);
	let placeVisible = $state(true);
	let placeTimer: number | undefined;

	// ?familyPreview=memory|birthday shows the special screens without real data (for testing).
	const preview = typeof location !== 'undefined' ? new URLSearchParams(location.search).get('familyPreview') : null;

	const photoDate = $derived.by(() => {
		const raw = asset?.exifInfo?.dateTimeOriginal ?? asset?.localDateTime;
		return raw ? new Date(raw) : null;
	});

	// Memories come from the server with a description like "3 years ago".
	const memoryYears = $derived.by(() => {
		if (preview === 'memory') return 3;
		const desc = asset?.exifInfo?.description ?? '';
		if (!/^\d+ years? ago$/.test(desc) || !photoDate) return null;
		return now.getFullYear() - photoDate.getFullYear();
	});

	type Celebrant = { name: string; age: number | null };
	const celebrant = $derived.by((): Celebrant | null => {
		if (preview === 'birthday') return { name: 'Ola', age: 27 };
		for (const person of asset?.people ?? []) {
			if (!person.birthDate || !person.name) continue;
			const born = new Date(person.birthDate);
			if (born.getDate() === now.getDate() && born.getMonth() === now.getMonth()) {
				return { name: person.name, age: now.getFullYear() - born.getFullYear() };
			}
		}
		return null;
	});

	// Title card: 6 s when a memory starts, 10 s on each birthday photo.
	let cardVisible = $state(false);
	let cardTimer: number | undefined;
	let lastMemoryKey = '';
	$effect(() => {
		const id = asset?.id;
		const years = memoryYears;
		const bday = celebrant;
		clearTimeout(cardTimer);
		if (!id) return;
		if (bday) {
			cardVisible = true;
			cardTimer = window.setTimeout(() => (cardVisible = false), 10000);
		} else if (years !== null && `${years}` !== lastMemoryKey) {
			lastMemoryKey = `${years}`;
			cardVisible = true;
			cardTimer = window.setTimeout(() => (cardVisible = false), 6000);
		} else {
			if (years === null) lastMemoryKey = '';
			cardVisible = false;
		}
	});

	const dateText = $derived(format(now, 'EEE, d MMMM', { locale: pl }));
	const timeText = $derived(format(now, 'HH:mm'));

	const where = $derived.by(() => {
		if (!asset) return '';
		const parts: string[] = [];
		const city = asset.exifInfo?.city;
		if (city) parts.push(city);
		const raw = asset.exifInfo?.dateTimeOriginal ?? asset.localDateTime;
		if (raw) parts.push(monthYear(new Date(raw)));
		return parts.join(' · ');
	});

	// A caption written by the sender stays on screen; memories carry a generated "N years ago".
	const caption = $derived.by(() => {
		const desc = asset?.exifInfo?.description?.trim() ?? '';
		return /^\d+ years? ago$/.test(desc) ? '' : desc;
	});

	// No dark corners. Only bright photos (snow, sky, beach) get a faint strip at the edge.
	const edgeShade = $derived.by(() => {
		const hash = asset?.thumbhash;
		if (!hash) return 0;
		try {
			const bytes = Uint8Array.from(atob(hash), (c) => c.charCodeAt(0));
			const { r, g, b } = thumbHashToAverageRGBA(bytes);
			const luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;
			return Math.min(0.42, Math.max(0, (luminance - 0.4) * 1.1));
		} catch {
			return 0;
		}
	});

	const avatarUrl = $derived(
		asset
			? `/api/Asset/${asset.id}/OwnerAvatar?clientIdentifier=${encodeURIComponent($clientIdentifierStore)}`
			: ''
	);

	function loadOwner(a: api.AssetResponseDto): Promise<Owner | null> {
		const key = a.ownerId;
		if (!owners.has(key)) {
			owners.set(
				key,
				fetch(`/api/Asset/${a.id}/Owner?clientIdentifier=${encodeURIComponent($clientIdentifierStore)}`, {
					headers: (api.defaults.headers as Record<string, string>) ?? {}
				})
					.then((r) => (r.ok ? r.json() : null))
					.then((u) => (u?.name ? { name: u.name as string, hasAvatar: !!u.hasAvatar } : null))
					.catch(() => null)
			);
		}
		return owners.get(key)!;
	}

	$effect(() => {
		const current = asset;
		placeVisible = true;
		clearTimeout(placeTimer);
		placeTimer = window.setTimeout(() => (placeVisible = false), 8000);
		if (!current) {
			owner = null;
			return;
		}
		loadOwner(current).then((o) => {
			if (asset?.id === current.id) owner = o;
		});
	});

	async function getWeather() {
		try {
			const res = await api.getWeather({ clientIdentifier: $clientIdentifierStore });
			if (res.status === 200) weather = res.data;
		} catch {
			// weather is optional
		}
	}

	onMount(() => {
		const tick = setInterval(() => (now = new Date()), 1000);
		getWeather();
		const weatherTick = setInterval(getWeather, 10 * 60 * 1000);
		return () => {
			clearInterval(tick);
			clearInterval(weatherTick);
			clearTimeout(placeTimer);
			clearTimeout(cardTimer);
		};
	});
</script>

{#if edgeShade > 0}
	<div class="edge edge-top" style="--edge: {edgeShade}" aria-hidden="true"></div>
	<div class="edge edge-bottom" style="--edge: {edgeShade}" aria-hidden="true"></div>
{/if}

<div class="family-corner">
	{#if $configStore.showClock}
		<div class="corner-row">
			<span class="corner-time">{timeText}</span>
			{#if $configStore.showWeatherDescription !== false && weather}
				<span class="corner-weather">
					<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true"
						><path d="M7 16a4 4 0 0 1 .5-8 5 5 0 0 1 9.6 1.5A3.5 3.5 0 0 1 17 16z"></path></svg
					>{temperature(weather.temperature)}
				</span>
			{/if}
		</div>
		<span class="corner-date">{dateText}</span>
	{/if}
</div>

<div class="family-bottom">
	<div class="family-card" class:hidden-soft={!cardVisible} aria-hidden={!cardVisible}>
		{#if celebrant}
			<span class="card-lead">Dziś urodziny</span>
			<span class="card-title">{genitive(celebrant.name)}</span>
			{#if celebrant.age !== null && celebrant.age > 0 && celebrant.age < 120}
				<span class="card-line">Kończy {age(celebrant.age)}. Zadzwońcie!</span>
			{:else}
				<span class="card-line">Zadzwońcie do {genitive(celebrant.name)}!</span>
			{/if}
		{:else if memoryYears !== null}
			<span class="card-title">{yearsAgo(memoryYears)}</span>
		{/if}
	</div>

	{#if asset && owner}
		<div class="family-from" class:hidden-soft={!placeVisible && !caption && !cardVisible}>
			{#if owner.hasAvatar}
				<img class="family-avatar" src={avatarUrl} alt="" />
			{:else}
				<span class="family-avatar family-initial" aria-hidden="true">{owner.name.slice(0, 1).toUpperCase()}</span>
			{/if}
			<div class="family-from-text">
				<span class="family-from-name">{owner.name}{caption ? '' : where ? ` · ${where}` : ''}</span>
				{#if caption}<span class="family-caption">{caption}</span>{/if}
			</div>
		</div>
	{/if}
</div>

<style>
	.edge {
		position: fixed;
		left: 0;
		right: 0;
		z-index: 5;
		pointer-events: none;
	}
	.edge-top {
		top: 0;
		height: 20vh;
		background: linear-gradient(to bottom, rgb(0 0 0 / var(--edge)), transparent);
	}
	.edge-bottom {
		bottom: 0;
		height: 18vh;
		background: linear-gradient(to top, rgb(0 0 0 / var(--edge)), transparent);
	}
	.family-corner,
	.family-bottom {
		position: fixed;
		z-index: 10;
		color: #fffaf2;
		font-family: 'Figtree Variable', 'Overpass', sans-serif;
		pointer-events: none;
		text-shadow:
			0 0.15vh 0.4vh rgb(0 0 0 / 0.55),
			0 0 2.5vh rgb(0 0 0 / 0.35);
	}
	.family-corner {
		top: 3.5vh;
		right: 3vw;
		display: flex;
		flex-direction: column;
		align-items: flex-end;
		gap: 0.4vh;
	}
	.corner-row {
		display: flex;
		align-items: baseline;
		gap: 2vh;
		line-height: 1;
		font-variant-numeric: tabular-nums;
	}
	.corner-time {
		font-size: 7.5vh;
		font-weight: 600;
		letter-spacing: -0.01em;
	}
	.corner-weather {
		display: flex;
		align-items: center;
		gap: 0.8vh;
		font-size: 4vh;
		font-weight: 600;
	}
	.corner-weather svg {
		width: 3.6vh;
		height: 3.6vh;
		filter: drop-shadow(0 0.15vh 0.4vh rgb(0 0 0 / 0.55));
	}
	.corner-date {
		font-size: 3.2vh;
		font-weight: 600;
	}
	.family-bottom {
		left: 3vw;
		bottom: 4vh;
		display: flex;
		flex-direction: column;
		align-items: flex-start;
		gap: 1.6vh;
		max-width: 60vw;
	}
	.family-from {
		display: flex;
		align-items: center;
		gap: 1.4vh;
		transition: opacity 1.2s cubic-bezier(0.22, 1, 0.36, 1);
	}
	.family-from-text {
		display: flex;
		flex-direction: column;
		gap: 0.3vh;
		min-width: 0;
	}
	.family-from-name {
		font-size: 3vh;
		font-weight: 600;
		line-height: 1.15;
	}
	.family-caption {
		font-size: 3.6vh;
		font-weight: 500;
		line-height: 1.25;
	}
	.family-avatar {
		width: 5vh;
		height: 5vh;
		border-radius: 50%;
		border: 0.3vh solid #fffaf2;
		object-fit: cover;
		flex-shrink: 0;
		background: #2a2622;
		box-shadow: 0 0.2vh 0.8vh rgb(0 0 0 / 0.4);
	}
	.family-initial {
		display: flex;
		align-items: center;
		justify-content: center;
		box-sizing: border-box;
		font-size: 2.5vh;
		font-weight: 700;
		background: #5b4a3c;
		text-shadow: none;
	}
	.family-card {
		display: flex;
		flex-direction: column;
		gap: 0.6vh;
		transition: opacity 1.2s cubic-bezier(0.22, 1, 0.36, 1);
	}
	.family-card.hidden-soft {
		position: absolute;
	}
	.card-lead {
		font-size: 3.6vh;
		font-weight: 600;
	}
	.card-title {
		font-family: 'Young Serif', serif;
		font-size: 10vh;
		line-height: 1;
	}
	.card-line {
		font-size: 3.6vh;
		font-weight: 500;
	}
	.hidden-soft {
		opacity: 0;
	}
	@media (prefers-reduced-motion: reduce) {
		.family-from,
		.family-card {
			transition: none;
		}
	}
</style>
