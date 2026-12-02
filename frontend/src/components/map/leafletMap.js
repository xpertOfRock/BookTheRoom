import { useEffect, useRef } from "react";
import L from "leaflet";
import "leaflet/dist/leaflet.css";

// Free OpenStreetMap tiles: no key needed, attribution required (https://operations.osmfoundation.org/policies/tiles/).
// Fine for a demo/student project; a production site with real traffic should use a tile provider
// (MapTiler, Stadia, Thunderforest...) with its own key.
export const TILE_URL = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
export const ATTRIBUTION = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors';

export const hasPoint = (lat, lng) => Number.isFinite(lat) && Number.isFinite(lng);

export const googleMapsUrl = (lat, lng) => `https://www.google.com/maps/search/?api=1&query=${lat},${lng}`;
export const directionsUrl = (lat, lng) => `https://www.google.com/maps/dir/?api=1&destination=${lat},${lng}`;

// A brand-coloured pin as an inline SVG, so no marker image files are needed (Leaflet's default
// icons break under webpack).
export const pinIcon = L.divIcon({
  className: "btr-map-pin",
  html: `<svg width="34" height="46" viewBox="0 0 34 46" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
      <path d="M17 1C8.2 1 1 8.1 1 16.9 1 28.8 17 45 17 45s16-16.2 16-28.1C33 8.1 25.8 1 17 1z"
            fill="#6740bd" stroke="#fff" stroke-width="2"/>
      <circle cx="17" cy="17" r="6" fill="#fff"/>
    </svg>`,
  iconSize: [34, 46],
  iconAnchor: [17, 45],
});

/**
 * Creates a Leaflet map in the returned ref's element and keeps it sized to its container
 * (maps inside modals/collapsed blocks are created at 0×0 and need invalidateSize()).
 */
export function useLeafletMap({ center, zoom = 15, options = {} }) {
  const containerRef = useRef(null);
  const mapRef = useRef(null);

  useEffect(() => {
    if (!containerRef.current || mapRef.current) return undefined;

    const map = L.map(containerRef.current, { center, zoom, zoomControl: true, ...options });
    L.tileLayer(TILE_URL, { attribution: ATTRIBUTION, maxZoom: 19 }).addTo(map);
    mapRef.current = map;

    const observer = new ResizeObserver(() => map.invalidateSize());
    observer.observe(containerRef.current);

    return () => {
      observer.disconnect();
      map.remove();
      mapRef.current = null;
    };
    // The map is created once; later center/zoom changes are applied by the caller via mapRef.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return { containerRef, mapRef };
}

/** Accepts "50.45, 30.52", "50.45 30.52" or a Google Maps link (…/@50.45,30.52,15z or ?q=50.45,30.52). */
export function parseCoordinates(text) {
  if (!text) return null;
  const s = String(text).trim();
  const match =
    s.match(/@(-?\d+(?:\.\d+)?),\s*(-?\d+(?:\.\d+)?)/) ||
    s.match(/[?&](?:q|query|ll|destination)=(-?\d+(?:\.\d+)?),\s*(-?\d+(?:\.\d+)?)/) ||
    s.match(/^(-?\d+(?:\.\d+)?)\s*[,;\s]\s*(-?\d+(?:\.\d+)?)$/);
  if (!match) return null;
  const lat = Number(match[1]);
  const lng = Number(match[2]);
  return Math.abs(lat) <= 90 && Math.abs(lng) <= 180 ? { latitude: lat, longitude: lng } : null;
}
