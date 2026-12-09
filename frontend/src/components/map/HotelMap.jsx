import { useEffect, useState } from "react";
import L from "leaflet";
import { useTranslation } from "react-i18next";
import { Box, Button, Flex, HStack, Icon, Text } from "@chakra-ui/react";
import { FaDirections, FaExternalLinkAlt, FaMapMarkerAlt } from "react-icons/fa";
import { directionsUrl, googleMapsUrl, pinIcon, useLeafletMap } from "./leafletMap";

/** Read-only map with the hotel's pin, plus links that open the place in Google Maps. */
function HotelMap({ latitude, longitude, name, address, height = "260px" }) {
  const { t } = useTranslation();
  const { containerRef, mapRef } = useLeafletMap({
    center: [latitude, longitude],
    zoom: 15,
    // The page scrolls past the map; wheel-zoom only after the user clicks into it.
    options: { scrollWheelZoom: false },
  });
  const [active, setActive] = useState(false);

  useEffect(() => {
    const map = mapRef.current;
    if (!map) return undefined;
    map.setView([latitude, longitude], map.getZoom());
    const marker = L.marker([latitude, longitude], { icon: pinIcon, title: name, keyboard: false }).addTo(map);
    if (name) marker.bindTooltip(name, { direction: "top", offset: [0, -40] });
    return () => marker.remove();
  }, [latitude, longitude, name, mapRef]);

  useEffect(() => {
    const map = mapRef.current;
    if (!map) return;
    if (active) map.scrollWheelZoom.enable();
    else map.scrollWheelZoom.disable();
  }, [active, mapRef]);

  return (
    <Box bg="white" borderRadius="card" boxShadow="card" overflow="hidden">
      <Box
        ref={containerRef}
        h={height}
        w="full"
        zIndex={0}
        onClick={() => setActive(true)}
        onMouseLeave={() => setActive(false)}
        aria-label={name ? t("map.showing", { name }) : t("map.showingPlace")}
        role="region"
      />
      <Flex p={4} gap={3} direction="column">
        {address && (
          <HStack align="start" spacing={2} color="gray.600" fontSize="sm">
            <Icon as={FaMapMarkerAlt} color="brand.500" mt={0.5} flexShrink={0} />
            <Text>{address}</Text>
          </HStack>
        )}
        <HStack spacing={2}>
          <Button
            as="a"
            href={directionsUrl(latitude, longitude)}
            target="_blank"
            rel="noopener noreferrer"
            size="sm"
            leftIcon={<FaDirections />}
            flex="1"
          >
            {t("map.directions")}
          </Button>
          <Button
            as="a"
            href={googleMapsUrl(latitude, longitude)}
            target="_blank"
            rel="noopener noreferrer"
            size="sm"
            variant="outline"
            rightIcon={<FaExternalLinkAlt size="0.7em" />}
            flex="1"
          >
            Google Maps
          </Button>
        </HStack>
      </Flex>
    </Box>
  );
}

export default HotelMap;
