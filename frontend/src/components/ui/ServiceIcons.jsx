import { HStack, Icon, Text, Tooltip } from "@chakra-ui/react";
import { serviceInfo } from "../../constants/hotelServices";

const MAX_ICONS = 5;

/** A row of small icons for a card (hover shows the name); the rest is shown as "+n". */
function ServiceIcons({ types = [], label }) {
  if (types.length === 0) return null;
  const shown = types.slice(0, MAX_ICONS);
  const more = types.length - shown.length;

  return (
    <HStack spacing={2} color="gray.500" aria-label={label}>
      {shown.map((type) => {
        const { label: name, icon } = serviceInfo(type);
        return (
          <Tooltip key={type} label={name} hasArrow openDelay={200}>
            <span>
              <Icon as={icon} boxSize={3.5} aria-label={name} />
            </span>
          </Tooltip>
        );
      })}
      {more > 0 && <Text fontSize="xs">+{more}</Text>}
    </HStack>
  );
}

export default ServiceIcons;
