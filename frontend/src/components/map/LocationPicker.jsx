import { useCallback, useEffect, useRef, useState } from "react";
import L from "leaflet";
import {
  Box,
  Button,
  Flex,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  HStack,
  Icon,
  Input,
  InputGroup,
  InputLeftElement,
  Spinner,
  Stack,
  Text,
} from "@chakra-ui/react";
import { FaCrosshairs, FaMapMarkerAlt, FaSearch } from "react-icons/fa";
import { hasPoint, parseCoordinates, pinIcon, useLeafletMap } from "./leafletMap";
import { reverseGeocode, searchAddress } from "../../services/address";

const WORLD = { center: [30, 10], zoom: 2 };
const round = (n) => Math.round(n * 1e7) / 1e7;

/**
 * Pick a point: search an address, click the map, drag the pin or paste coordinates / a Google Maps link.
 * Every new point is reverse-geocoded and passed to onAddressFound so the form can fill its address fields.
 *
 * value = { latitude, longitude } | null; onChange(point | null); onAddressFound(geocodedAddress)
 */
function LocationPicker({ value, onChange, onAddressFound, height = "300px" }) {
  const point = value && hasPoint(value.latitude, value.longitude) ? value : null;
  const { containerRef, mapRef } = useLeafletMap(
    point ? { center: [point.latitude, point.longitude], zoom: 16 } : WORLD
  );
  const markerRef = useRef(null);
  const lookupId = useRef(0);

  const [query, setQuery] = useState("");
  const [results, setResults] = useState(null);
  const [searching, setSearching] = useState(false);
  const [looking, setLooking] = useState(false);
  const [message, setMessage] = useState(null); // { status: "error" | "info", text }
  const [coordsText, setCoordsText] = useState(point ? `${point.latitude}, ${point.longitude}` : "");
  const [coordsError, setCoordsError] = useState("");

  // Keep latest callbacks without re-binding Leaflet handlers.
  const callbacks = useRef({ onChange, onAddressFound });
  callbacks.current = { onChange, onAddressFound };

  const lookUpAddress = useCallback(async (lat, lng) => {
    const id = ++lookupId.current;
    setLooking(true);
    setMessage(null);
    const result = await reverseGeocode(lat, lng);
    if (id !== lookupId.current) return; // a newer point was chosen meanwhile
    setLooking(false);
    if (result.ok) {
      callbacks.current.onAddressFound?.(result.data);
      setMessage({ status: "info", text: result.data.formattedAddress });
    } else {
      setMessage({ status: "error", text: result.message });
    }
  }, []);

  // Single entry point for every way of choosing a point.
  const choosePoint = useCallback(
    (lat, lng, { geocode = true, zoom } = {}) => {
      const next = { latitude: round(lat), longitude: round(lng) };
      callbacks.current.onChange(next);
      setCoordsText(`${next.latitude}, ${next.longitude}`);
      setCoordsError("");
      const map = mapRef.current;
      if (map) map.setView([next.latitude, next.longitude], zoom ?? Math.max(map.getZoom(), 16));
      if (geocode) lookUpAddress(next.latitude, next.longitude);
    },
    [lookUpAddress, mapRef]
  );

  // Click on the map = put the pin there.
  useEffect(() => {
    const map = mapRef.current;
    if (!map) return undefined;
    const onClick = (e) => choosePoint(e.latlng.lat, e.latlng.lng, { zoom: map.getZoom() });
    map.on("click", onClick);
    return () => map.off("click", onClick);
  }, [choosePoint, mapRef]);

  // Draw / move the draggable pin whenever the value changes.
  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;
    if (!point) {
      markerRef.current?.remove();
      markerRef.current = null;
      return;
    }
    if (!markerRef.current) {
      const marker = L.marker([point.latitude, point.longitude], { icon: pinIcon, draggable: true, autoPan: true });
      marker.on("dragend", () => {
        const { lat, lng } = marker.getLatLng();
        choosePoint(lat, lng, { zoom: map.getZoom() });
      });
      markerRef.current = marker.addTo(map);
      // The point can arrive after the map was created (edit form): bring it into view.
      map.setView([point.latitude, point.longitude], Math.max(map.getZoom(), 16));
    } else {
      markerRef.current.setLatLng([point.latitude, point.longitude]);
    }
  }, [point, choosePoint, mapRef]);

  // Show the current point in the text field when it is set from outside (e.g. the edit form loads).
  const lat = point?.latitude;
  const lng = point?.longitude;
  useEffect(() => {
    setCoordsText(lat === undefined ? "" : `${lat}, ${lng}`);
  }, [lat, lng]);

  const runSearch = async () => {
    const q = query.trim();
    if (q.length < 3) {
      setMessage({ status: "error", text: "Type at least 3 characters." });
      return;
    }
    setSearching(true);
    setMessage(null);
    const result = await searchAddress(q);
    setSearching(false);
    if (!result.ok) {
      setResults(null);
      setMessage({ status: "error", text: result.message });
      return;
    }
    setResults(result.data);
    if (result.data.length === 0) {
      setMessage({ status: "error", text: "Nothing found. Try the street and city, or click the map." });
    } else if (result.data.length === 1) {
      pickResult(result.data[0]);
    }
  };

  // A search result already contains the address, so no extra reverse lookup is needed.
  const pickResult = (r) => {
    setResults(null);
    choosePoint(r.latitude, r.longitude, { geocode: false, zoom: 17 });
    callbacks.current.onAddressFound?.(r);
    setMessage({ status: "info", text: r.formattedAddress });
  };

  const applyCoordsText = () => {
    if (!coordsText.trim()) {
      callbacks.current.onChange(null);
      setCoordsError("");
      return;
    }
    const parsed = parseCoordinates(coordsText);
    if (!parsed) {
      setCoordsError("Use “latitude, longitude” (e.g. 34.0944, -118.3744) or paste a Google Maps link.");
      return;
    }
    setCoordsError("");
    if (point && round(parsed.latitude) === point.latitude && round(parsed.longitude) === point.longitude) return;
    choosePoint(parsed.latitude, parsed.longitude, { zoom: 17 });
  };

  return (
    <Stack spacing={3}>
      <Box position="relative">
        <HStack>
          <InputGroup>
            <InputLeftElement pointerEvents="none" color="gray.400">
              <FaSearch />
            </InputLeftElement>
            <Input
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === "Enter") {
                  e.preventDefault(); // don't submit the surrounding form
                  runSearch();
                }
                if (e.key === "Escape") setResults(null);
              }}
              placeholder="Search: hotel name, street and city"
              aria-label="Search for an address"
            />
          </InputGroup>
          <Button onClick={runSearch} isLoading={searching} flexShrink={0}>
            Find
          </Button>
        </HStack>

        {results?.length > 1 && (
          <Stack
            position="absolute"
            top="calc(100% + 4px)"
            left={0}
            right={0}
            zIndex={1000}
            bg="white"
            borderRadius="md"
            boxShadow="lg"
            borderWidth="1px"
            spacing={0}
            role="listbox"
            maxH="240px"
            overflowY="auto"
          >
            {results.map((r) => (
              <Button
                key={`${r.latitude},${r.longitude}`}
                variant="ghost"
                justifyContent="flex-start"
                h="auto"
                py={2.5}
                px={3}
                borderRadius={0}
                fontWeight="normal"
                whiteSpace="normal"
                textAlign="left"
                leftIcon={<Icon as={FaMapMarkerAlt} color="brand.500" />}
                onClick={() => pickResult(r)}
                role="option"
              >
                <Text fontSize="sm" noOfLines={2}>
                  {r.formattedAddress}
                </Text>
              </Button>
            ))}
          </Stack>
        )}
      </Box>

      <Box position="relative" borderRadius="lg" overflow="hidden" borderWidth="1px">
        <Box ref={containerRef} h={height} w="full" zIndex={0} cursor="crosshair" />
        {!point && (
          <Flex
            position="absolute"
            bottom={3}
            left="50%"
            transform="translateX(-50%)"
            bg="white"
            px={3}
            py={1.5}
            borderRadius="full"
            boxShadow="md"
            fontSize="sm"
            align="center"
            gap={2}
            pointerEvents="none"
            zIndex={500}
            whiteSpace="nowrap"
          >
            <Icon as={FaCrosshairs} color="brand.500" />
            Click the map to put the pin
          </Flex>
        )}
      </Box>

      {(looking || message) && (
        <HStack fontSize="sm" color={message?.status === "error" ? "red.500" : "gray.600"} align="start">
          {looking ? <Spinner size="xs" mt={1} /> : <Icon as={FaMapMarkerAlt} mt={0.5} flexShrink={0} />}
          <Text>{looking ? "Looking up the address…" : message.text}</Text>
        </HStack>
      )}

      <FormControl isInvalid={Boolean(coordsError)}>
        <FormLabel fontSize="sm" mb={1}>
          Coordinates
        </FormLabel>
        <HStack>
          <Input
            value={coordsText}
            onChange={(e) => setCoordsText(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === "Enter") {
                e.preventDefault();
                applyCoordsText();
              }
            }}
            onBlur={applyCoordsText}
            placeholder="34.0944, -118.3744"
            fontFamily="mono"
            fontSize="sm"
          />
          {point && (
            <Button
              variant="ghost"
              size="sm"
              flexShrink={0}
              onClick={() => {
                setCoordsText("");
                setMessage(null);
                callbacks.current.onChange(null);
              }}
            >
              Remove pin
            </Button>
          )}
        </HStack>
        {coordsError ? (
          <FormErrorMessage>{coordsError}</FormErrorMessage>
        ) : (
          <FormHelperText>Latitude, longitude — or paste a link from Google Maps.</FormHelperText>
        )}
      </FormControl>
    </Stack>
  );
}

export default LocationPicker;
