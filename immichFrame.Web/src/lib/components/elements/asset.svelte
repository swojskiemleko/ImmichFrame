<script lang="ts">
	import { untrack } from 'svelte';
	import {
		type AlbumResponseDto,
		type AssetResponseDto,
		type AssetFaceResponseDto
	} from '$lib/immichFrameApi';
	import { isVideoAsset } from '$lib/constants/asset-type';
	import { decodeBase64 } from '$lib/utils';
	import { thumbHashToDataURL } from 'thumbhash';
	import AssetInfo from '$lib/components/elements/asset-info.svelte';
	import ImageOverlay from '$lib/components/elements/imageoverlay/image-overlay.svelte';

	interface Props {
		asset: [
			url: string,
			asset: AssetResponseDto,
			faces: AssetFaceResponseDto[],
			albums: AlbumResponseDto[]
		];
		showLocation: boolean;
		showPhotoDate: boolean;
		showImageDesc: boolean;
		showPeopleDesc: boolean;
		showTagsDesc: boolean;
		showAlbumName: boolean;
		imageFill: boolean;
		imageZoom: boolean;
		imagePan: boolean;
		interval: number;
		split: boolean;
		showInfo: boolean;
		playAudio: boolean;
		smartFit?: boolean;
		onVideoWaiting?: () => void;
		onVideoPlaying?: () => void;
		onAssetError?: () => void;
	}

	let {
		asset,
		showLocation,
		showPhotoDate,
		showImageDesc,
		showPeopleDesc,
		showTagsDesc,
		showAlbumName,
		imageFill,
		imageZoom,
		imagePan,
		interval,
		split,
		showInfo = $bindable(false),
		playAudio,
		smartFit = false,
		onVideoWaiting = () => {},
		onVideoPlaying = () => {},
		onAssetError = () => {}
	}: Props = $props();

	let debug = false;
	const isVideo = $derived(isVideoAsset(asset[1]));

	// Re-evaluate only when the asset changes; keep the interval stable for the
	// lifetime of the current asset so zoom/pan animations don't restart.
	const animationDuration = $derived.by(() => {
		void asset[1].id;
		return untrack(() => interval);
	});

	let videoElement = $state<HTMLVideoElement | null>(null);

	$effect(() => {
		asset[0];
		return () => {
			if (videoElement) {
				videoElement.pause();
				videoElement.src = '';
				videoElement.removeAttribute('src');
				videoElement.srcObject = null;
				videoElement.load();
			}
		};
	});

	let hasPerson = $derived((asset[1].people?.filter((x) => x.name).length ?? 0) > 0);
	let zoomIn = $derived(zoomEffect());
	let panDirection = $derived(panEffect());
	const enableZoom = $derived(imageZoom && !isVideo);
	const enablePan = $derived(imagePan && !isVideo);

	const thumbhashUrl = $derived(getThumbhashUrl());

	function getThumbhashUrl() {
		const hash = asset[1].thumbhash;
		if (!hash) return '';
		try {
			return thumbHashToDataURL(decodeBase64(hash));
		} catch {
			return '';
		}
	}

	function GetFace(i: number) {
		const faces = asset[2] as AssetFaceResponseDto[];
		const namedFaces = faces.filter((x) => x.person?.name);
		return namedFaces[i] ?? null;
	}

	function getFaceMetric(
		i: number,
		prop: 'x1' | 'x2' | 'y1' | 'y2' | 'centerX' | 'centerY' | 'width' | 'height'
	): number {
		const face = GetFace(i);
		if (!face) return 0;

		const {
			boundingBoxX1 = 0,
			boundingBoxX2 = 0,
			boundingBoxY1 = 0,
			boundingBoxY2 = 0,
			imageWidth = 1,
			imageHeight = 1
		} = face;

		switch (prop) {
			case 'x1':
				return calcPercent(boundingBoxX1, imageWidth);
			case 'x2':
				return calcPercent(boundingBoxX2, imageWidth);
			case 'y1':
				return calcPercent(boundingBoxY1, imageHeight);
			case 'y2':
				return calcPercent(boundingBoxY2, imageHeight);
			case 'width':
				return calcPercent(boundingBoxX2 - boundingBoxX1, imageWidth);
			case 'height':
				return calcPercent(boundingBoxY2 - boundingBoxY1, imageHeight);
			case 'centerX':
				return calcPercent(boundingBoxX1 + (boundingBoxX2 - boundingBoxX1) / 2, imageWidth);
			case 'centerY':
				return calcPercent(boundingBoxY1 + (boundingBoxY2 - boundingBoxY1) / 2, imageHeight);
		}
	}

	function calcPercent(number1: number, number2: number) {
		return (number1 / number2) * 100;
	}

	function zoomEffect() {
		return 0.5 > Math.random();
	}

	function panEffect() {
		const directions = ['left', 'right', 'up', 'down'];
		return directions[Math.floor(Math.random() * directions.length)];
	}

	function getScaleValues() {
		if (imageZoom && imagePan) {
			// When both zoom and pan are enabled make sure we have minimum zoom to cover pan offset
			const minScale = 1.15;
			const maxScale = 1.35;
			return {
				startScale: zoomIn ? minScale : maxScale,
				endScale: zoomIn ? maxScale : minScale
			};
		} else if (imageZoom) {
			// Original zoom behavior when only zoom is enabled
			return {
				startScale: zoomIn ? 1 : 1.3,
				endScale: zoomIn ? 1.3 : 1
			};
		} else {
			// No zoom but pan give pan slight scale to avoid edges
			const panScale = imagePan ? 1.1 : 1;
			return {
				startScale: panScale,
				endScale: panScale
			};
		}
	}

	let scaleValues = $derived(getScaleValues());

	// Smart fit (family style): fill the screen and keep faces in frame. Photos whose shape is
	// too different from the screen (single portraits, panoramas) are shown whole on a blurred
	// copy of themselves instead of black bars.
	let boxW = $state(0);
	let boxH = $state(0);
	let natW = $state(0);
	let natH = $state(0);
	let bgCanvas = $state<HTMLCanvasElement | null>(null);
	let imgElement = $state<HTMLImageElement | null>(null);

	const exifSize = $derived.by(() => {
		const exif = asset[1].exifInfo;
		let w = exif?.exifImageWidth ?? 0;
		let h = exif?.exifImageHeight ?? 0;
		if ([5, 6, 7, 8].includes(Number(exif?.orientation ?? 0))) [w, h] = [h, w];
		return { w, h };
	});

	const fit = $derived.by(() => {
		const w = natW || exifSize.w;
		const h = natH || exifSize.h;
		if (!smartFit || !w || !h || !boxW || !boxH) return { cover: smartFit, x: 50, y: 50 };
		const s = Math.max(boxW / w, boxH / h);
		const dispW = w * s;
		const dispH = h * s;
		const visible = (boxW * boxH) / (dispW * dispH);
		if (visible < 0.6) return { cover: false, x: 50, y: 50 };

		// Focus on the box around all detected faces; without faces aim a bit above the middle.
		let cx = 0.5;
		let cy = 0.4;
		const faces = (asset[2] ?? [])
			.filter((f) => f.imageWidth && f.imageHeight)
			.map((f) => ({
				x1: (f.boundingBoxX1 ?? 0) / f.imageWidth!,
				x2: (f.boundingBoxX2 ?? 0) / f.imageWidth!,
				y1: (f.boundingBoxY1 ?? 0) / f.imageHeight!,
				y2: (f.boundingBoxY2 ?? 0) / f.imageHeight!
			}));
		if (faces.length) {
			const x1 = Math.min(...faces.map((f) => f.x1));
			const x2 = Math.max(...faces.map((f) => f.x2));
			const y1 = Math.min(...faces.map((f) => f.y1));
			const y2 = Math.max(...faces.map((f) => f.y2));
			cx = (x1 + x2) / 2;
			cy = (y1 + y2) / 2;
		}
		const overX = dispW - boxW;
		const overY = dispH - boxH;
		const clamp = (v: number, max: number) => Math.min(max, Math.max(0, v));
		const offX = clamp(cx * dispW - boxW / 2, overX);
		const offY = clamp(cy * dispH - boxH * 0.42, overY);
		return {
			cover: true,
			x: overX > 1 ? (offX / overX) * 100 : 50,
			y: overY > 1 ? (offY / overY) * 100 : 50
		};
	});

	function drawBackground() {
		const img = imgElement;
		const canvas = bgCanvas;
		if (!img || !canvas || !img.naturalWidth) return;
		const ctx = canvas.getContext('2d');
		if (!ctx) return;
		const cw = canvas.width;
		const ch = canvas.height;
		const s = Math.max(cw / img.naturalWidth, ch / img.naturalHeight);
		const w = img.naturalWidth * s;
		const h = img.naturalHeight * s;
		ctx.drawImage(img, (cw - w) / 2, (ch - h) / 2, w, h);
		ctx.fillStyle = 'rgba(0,0,0,0.25)';
		ctx.fillRect(0, 0, cw, ch);
	}

	$effect(() => {
		if (smartFit && !fit.cover && bgCanvas && natW) drawBackground();
	});

	export const pause = async () => {
		if (!asset) return;
		if (isVideo && videoElement) {
			videoElement.pause();
		}
	};

	export const play = async () => {
		if (!asset) return;
		if (isVideo && videoElement) {
			try {
				await videoElement.play();
			} catch {
				// Autoplay might be blocked; ignore.
			}
		}
	};
</script>

{#if showInfo}
	<ImageOverlay asset={asset[1]} albums={asset[3]} />
{/if}

{#if smartFit && !isVideo}
	<div
		class="immichframe_image absolute inset-0 overflow-hidden bg-black"
		bind:clientWidth={boxW}
		bind:clientHeight={boxH}
	>
		{#if !fit.cover}
			<canvas
				bind:this={bgCanvas}
				width={boxW >= boxH ? 48 : 30}
				height={boxW >= boxH ? 30 : 48}
				class="smart-bg"
				aria-hidden="true"
			></canvas>
		{/if}
		<img
			bind:this={imgElement}
			class="absolute inset-0 w-full h-full {fit.cover ? 'object-cover' : 'object-contain'}"
			style="object-position: {fit.x}% {fit.y}%;"
			src={asset[0]}
			alt=""
			onload={() => {
				natW = imgElement?.naturalWidth ?? 0;
				natH = imgElement?.naturalHeight ?? 0;
			}}
			onerror={() => {
				console.error('Image failed to load:', asset[0]);
				onAssetError();
			}}
		/>
	</div>
{:else}
<div class="immichframe_image relative place-self-center overflow-hidden">
	<!-- Container with zoom-effect -->
	<div
		class="relative w-full h-full {enableZoom ? 'zoom' : ''} {enablePan ? 'pan' : ''}"
		style="
			--interval: {animationDuration + 2}s;
			--originX: {hasPerson && !isVideo ? getFaceMetric(0, 'centerX') + '%' : 'center'};
			--originY: {hasPerson && !isVideo ? getFaceMetric(0, 'centerY') + '%' : 'center'};
			--start-scale: {scaleValues.startScale};
			--end-scale: {scaleValues.endScale};
			--pan-start-x: {panDirection === 'left' ? '5%' : panDirection === 'right' ? '-5%' : '0'};
			--pan-end-x: {panDirection === 'left' ? '-5%' : panDirection === 'right' ? '5%' : '0'};
			--pan-start-y: {panDirection === 'up' ? '5%' : panDirection === 'down' ? '-5%' : '0'};
			--pan-end-y: {panDirection === 'up' ? '-5%' : panDirection === 'down' ? '5%' : '0'};"
	>
		{#if debug}
			{#each asset[2]?.map((x) => x.person?.name) ?? [] as _, i}
				<div
					class="face z-900 bg-red-600 absolute"
					style="top: {getFaceMetric(i, 'y1')}%;
						   left: {getFaceMetric(i, 'x1')}%;
						   width: {getFaceMetric(i, 'width')}%;
						   height: {getFaceMetric(i, 'height')}%;"
				></div>
				<div
					class="centerface z-999 w-1 h-1 bg-blue-600 absolute"
					style="top: {getFaceMetric(i, 'centerY')}%;
						   left: {getFaceMetric(i, 'centerX')}%;"
				></div>
			{/each}
		{/if}

		{#if isVideo}
			<!-- Autoplay might be blocked by the browser when playAudio is enabled -->
			<video
				bind:this={videoElement}
				class="{imageFill
					? 'w-screen max-h-screen h-dvh-safe object-cover'
					: 'max-h-screen h-dvh-safe max-w-full object-contain'} w-full h-full"
				src={asset[0]}
				autoplay={!playAudio}
				muted={!playAudio}
				playsinline
				preload="metadata"
				disableRemotePlayback
				poster={thumbhashUrl}
				onloadstart={async (e) => {
					e.currentTarget.currentTime = 0;
					if (playAudio) {
						try {
							await play();
						} catch {
							// Autoplay might be blocked; ignore.
						}
					}
				}}
				onerror={() => {
					console.error('Video failed to load:', asset[0]);
					onAssetError();
				}}
				onwaiting={onVideoWaiting}
				onplaying={onVideoPlaying}
			></video>
		{:else}
			<img
				class="{imageFill
					? 'w-screen max-h-screen h-dvh-safe object-cover'
					: 'max-h-screen h-dvh-safe max-w-full object-contain'} w-full h-full"
				src={asset[0]}
				alt="data"
				onerror={() => {
					console.error('Image failed to load:', asset[0]);
					onAssetError();
				}}
			/>
		{/if}
	</div>
</div>
{/if}
<AssetInfo
	asset={asset[1]}
	albums={asset[3]}
	{showLocation}
	{showPhotoDate}
	{showImageDesc}
	{showPeopleDesc}
	{showTagsDesc}
	{showAlbumName}
	{split}
/>
{#if !smartFit || isVideo}
	<img class="absolute flex w-full h-full z-[-1]" src={thumbhashUrl} alt="data" />
{/if}

<style>
	.smart-bg {
		position: absolute;
		inset: 0;
		width: 100%;
		height: 100%;
		filter: blur(2.5vh);
		transform: scale(1.08);
	}

	.zoom {
		animation: zoom var(--interval) ease-out forwards;
		transform-origin: var(--originX, center) var(--originY, center);
	}

	.pan {
		animation: pan var(--interval) ease-in-out forwards;
	}

	.zoom.pan {
		animation: zoom-pan var(--interval) ease-in-out forwards;
		transform-origin: var(--originX, center) var(--originY, center);
	}

	@keyframes zoom {
		from {
			transform: scale(var(--start-scale, 1));
		}
		to {
			transform: scale(var(--end-scale, 1.3));
		}
	}

	@keyframes pan {
		from {
			transform: translateX(var(--pan-start-x, 0)) translateY(var(--pan-start-y, 0))
				scale(var(--start-scale, 1));
		}
		to {
			transform: translateX(var(--pan-end-x, 0)) translateY(var(--pan-end-y, 0))
				scale(var(--end-scale, 1));
		}
	}

	@keyframes zoom-pan {
		from {
			transform: translateX(var(--pan-start-x, 0)) translateY(var(--pan-start-y, 0))
				scale(var(--start-scale, 1));
		}
		to {
			transform: translateX(var(--pan-end-x, 0)) translateY(var(--pan-end-y, 0))
				scale(var(--end-scale, 1.3));
		}
	}
</style>
