import { useState } from "react";
import {
  Badge,
  Box,
  Flex,
  HStack,
  Icon,
  Image,
  LinkBox,
  LinkOverlay,
  Skeleton,
  SkeletonText,
  Text,
} from "@chakra-ui/react";
import { Link as RouterLink } from "react-router-dom";
import { FaStar, FaMapMarkerAlt, FaImage, FaArrowRight } from "react-icons/fa";
import { useTranslation } from "react-i18next";

// The backend sends "No Image" when an entity has no photos.
const hasImage = (src) => Boolean(src) && src !== "No Image";

export function StarRating({ value = 0, max = 5, size = 3 }) {
  const { t } = useTranslation();
  return (
    <HStack spacing={0.5} aria-label={t("listing.starsOf", { value, max })}>
      {Array.from({ length: max }, (_, i) => (
        <Icon key={i} as={FaStar} boxSize={size} color={i < value ? "accent.400" : "gray.300"} />
      ))}
    </HStack>
  );
}

/**
 * Clickable card for hotels, apartments and rooms. The whole card is a link
 * (not only a small "View" button), with hover lift and image zoom.
 */
function PropertyCard({
  to,
  state,
  image,
  title,
  location,
  userScore,
  stars,
  price,
  priceSuffix,
  meta,
  tag,
  // Optional row of small icons, e.g. the facilities of a hotel.
  features,
}) {
  const { t } = useTranslation();
  const showScore = userScore !== undefined && userScore !== null && userScore > 0;
  // A broken image URL shows the placeholder instead of an empty box.
  const [imageFailed, setImageFailed] = useState(false);

  return (
    <LinkBox
      as="article"
      role="group"
      bg="white"
      borderRadius="card"
      overflow="hidden"
      boxShadow="card"
      borderWidth="1px"
      borderColor="gray.100"
      display="flex"
      flexDirection="column"
      h="full"
      transition="transform 0.2s ease, box-shadow 0.2s ease"
      _hover={{ transform: "translateY(-4px)", boxShadow: "cardHover" }}
      _focusWithin={{ boxShadow: "outline" }}
    >
      <Box position="relative" h="200px" overflow="hidden" bg="brand.50">
        {hasImage(image) && !imageFailed ? (
          <Image
            src={image}
            alt={title}
            loading="lazy"
            w="full"
            h="full"
            objectFit="cover"
            transition="transform 0.4s ease"
            _groupHover={{ transform: "scale(1.06)" }}
            onError={() => setImageFailed(true)}
          />
        ) : (
          <Flex h="full" align="center" justify="center" direction="column" color="brand.300" gap={2}>
            <Icon as={FaImage} boxSize={10} />
            <Text fontSize="sm">{t("listing.noPhotos")}</Text>
          </Flex>
        )}

        {showScore && (
          <Badge
            position="absolute"
            top={3}
            left={3}
            px={2}
            py={1}
            borderRadius="md"
            bg="white"
            color="gray.800"
            boxShadow="md"
            display="flex"
            alignItems="center"
            gap={1}
            textTransform="none"
            fontSize="sm"
          >
            <Icon as={FaStar} color="accent.400" />
            {Number(userScore).toFixed(1)}
          </Badge>
        )}

        {tag && (
          <Badge
            position="absolute"
            top={3}
            right={3}
            px={2}
            py={1}
            borderRadius="md"
            colorScheme="brand"
            variant="solid"
            textTransform="none"
          >
            {tag}
          </Badge>
        )}
      </Box>

      <Flex direction="column" p={4} flex="1" gap={2}>
        <LinkOverlay as={RouterLink} to={to} state={state}>
          <Text fontWeight="bold" fontSize="lg" noOfLines={1} _groupHover={{ color: "brand.600" }}>
            {title}
          </Text>
        </LinkOverlay>

        {location && (
          <HStack spacing={1.5} color="gray.500" fontSize="sm">
            <Icon as={FaMapMarkerAlt} flexShrink={0} />
            <Text noOfLines={1}>{location}</Text>
          </HStack>
        )}

        {stars > 0 && <StarRating value={stars} />}

        {features}

        <Box flex="1" />

        <Flex align="center" justify="space-between" pt={2} borderTopWidth="1px" borderColor="gray.100">
          {price !== undefined && price !== null ? (
            <Text>
              <Text as="span" fontWeight="bold" fontSize="lg" color="brand.700">
                ${price}
              </Text>{" "}
              <Text as="span" color="gray.500" fontSize="sm">
                {priceSuffix ?? t("listing.perNight")}
              </Text>
            </Text>
          ) : (
            <Text color="gray.500" fontSize="sm">
              {meta}
            </Text>
          )}
          <HStack spacing={1} color="brand.600" fontSize="sm" fontWeight="semibold">
            <Text>{t("listing.view")}</Text>
            <Icon as={FaArrowRight} transition="transform 0.2s" _groupHover={{ transform: "translateX(3px)" }} />
          </HStack>
        </Flex>

        {price !== undefined && price !== null && meta && (
          <Text color="gray.400" fontSize="xs">
            {meta}
          </Text>
        )}
      </Flex>
    </LinkBox>
  );
}

export function PropertyCardSkeleton() {
  return (
    <Box bg="white" borderRadius="card" overflow="hidden" boxShadow="card">
      <Skeleton h="200px" startColor="brand.50" endColor="brand.100" />
      <Box p={4}>
        <Skeleton h="20px" w="70%" mb={3} />
        <SkeletonText noOfLines={2} spacing={2} skeletonHeight={3} />
      </Box>
    </Box>
  );
}

export default PropertyCard;
