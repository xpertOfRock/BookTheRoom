import React, { useEffect, useState } from "react";
import { useParams, useNavigate } from "react-router-dom";
import Lightbox from "yet-another-react-lightbox";
import "yet-another-react-lightbox/styles.css";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faChevronLeft } from "@fortawesome/free-solid-svg-icons";
import { fetchHotel } from "../../services/hotels";
import useTranslatedTexts from "../../hooks/useTranslatedTexts";
import TranslationNote from "../../components/ui/TranslationNote";
import { fetchRooms } from "../../services/rooms";
import { postComment } from "../../services/comments";
import { getCurrentUserId } from "../../services/auth";
import RoomsSection from "../../components/hotel/subcomponents/HotelDetails/RoomsSection";
import HotelFacilities from "../../components/hotel/subcomponents/HotelDetails/HotelFacilities";
import CommentSection from "../../components/shared/CommentsSection";
import PhotoGallery from "../../components/ui/PhotoGallery";
import {
  Box,
  Button,
  Grid,
  Heading,
  HStack,
  Skeleton,
  SkeletonText,
  Text,
  VStack,
  Flex,
} from "@chakra-ui/react";
import EmptyState from "../../components/ui/EmptyState";
import { StarRating } from "../../components/ui/PropertyCard";
import HotelMap from "../../components/map/HotelMap";
import { hasPoint } from "../../components/map/leafletMap";
import { FaMapMarkerAlt } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { localizeAddress } from "../../i18n/names";

function HotelDetails() {
  const { t } = useTranslation();
  const { id } = useParams();
  const navigate = useNavigate();
  const [hotel, setHotel] = useState(null);
  const [loading, setLoading] = useState(true);
  const [rooms, setRooms] = useState([]);
  const [filter, setFilter] = useState({ search: "", sortItem: "name", sortOrder: "asc", categories: [], minPrice: null, maxPrice: null, checkIn: null, checkOut: null });
  const defaultCheckIn = new Date(Date.now() + 86400000).toISOString().split("T")[0];
  const defaultCheckOut = new Date(Date.now() + 172800000).toISOString().split("T")[0];
  const [isLightboxOpen, setIsLightboxOpen] = useState(false);
  const [photoIndex, setPhotoIndex] = useState(0);
  const [redirectCheckIn, setCheckIn] = useState(defaultCheckIn);
  const [redirectCheckOut, setCheckOut] = useState(defaultCheckOut);
  const currentUserId = getCurrentUserId();

  const [roomsLoading, setRoomsLoading] = useState(true);

  useEffect(() => {
    (
      async () => {
      try {
        setHotel(
          await fetchHotel(id)
        );
      }catch(error) {
        console.log(error);
      }
      finally {
        setLoading(false);
      }
    })();
  }, [id]);

  // Show available rooms for the default dates right away instead of an empty list
  // until the user presses "Apply".
  useEffect(() => {
    let cancelled = false;
    setRoomsLoading(true);
    fetchRooms(id, { checkIn: defaultCheckIn, checkOut: defaultCheckOut })
      .then((data) => !cancelled && setRooms(data || []))
      .catch(() => !cancelled && setRooms([]))
      .finally(() => !cancelled && setRoomsLoading(false));
    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  const handleFilterApply = async () => {
    setCheckIn(filter.checkIn);
    setCheckOut(filter.checkOut);
    setRoomsLoading(true);
    try {
      setRooms((await fetchRooms(id, filter)) || []);
    } catch {
      setRooms([]);
    } finally {
      setRoomsLoading(false);
    }
  };

  const hasRatedComments = Array.isArray(hotel?.comments) && hotel.comments.some(c => c.userId === currentUserId && c.userScore > 0);


  const handleImageClick = index => { setPhotoIndex(index); setIsLightboxOpen(true); };
  const addComment = async payload => { await postComment(payload); setHotel(await fetchHotel(id)); };

  // The hotel name stays as it is; only the description is translated.
  const texts = useTranslatedTexts(hotel ? `hotel/${hotel.id}` : null, { description: hotel?.description });

  if (loading) {
    return (
      <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
        <Skeleton h="36px" w="40%" mb={6} />
        <Grid templateColumns={{ base: "minmax(0, 1fr)", xl: "repeat(2, minmax(0, 1fr))" }} gap={8}>
          <Skeleton h="432px" borderRadius="card" />
          <SkeletonText noOfLines={8} spacing={4} />
        </Grid>
      </Box>
    );
  }
  if (!hotel) {
    return (
      <Box maxW="xl" mx="auto" py={20} px={4}>
        <EmptyState
          title={t("hotels.notFound")}
          description={t("hotels.notFoundText")}
          actionLabel={t("hotels.backToHotels")}
          onAction={() => navigate("/hotels")}
        />
      </Box>
    );
  }

  const { images = [], name, userScore } = hotel;
  const address = localizeAddress(hotel.address);
  const slides = images.map(src => ({ src }));
  const hasMap = hasPoint(hotel.latitude, hotel.longitude);

  return (
    <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
      <Button
        variant="ghost"
        size="sm"
        leftIcon={<FontAwesomeIcon icon={faChevronLeft} />}
        onClick={() => navigate("/hotels")}
        mb={3}
        ml={-3}
      >
        {t("hotels.all")}
      </Button>
      <Flex mb={8} direction={{ base: "column", md: "row" }} justify="space-between" align={{ md: "flex-end" }} gap={4}>
        <Box>
          <Heading size="2xl" noOfLines={2}>{name}</Heading>
          <HStack mt={2} spacing={4} color="gray.500" wrap="wrap">
            {hotel.rating > 0 && <StarRating value={hotel.rating} size={4} />}
            {hasMap ? (
              <Button
                variant="link"
                color="gray.500"
                fontWeight="normal"
                whiteSpace="normal"
                textAlign="left"
                leftIcon={<FaMapMarkerAlt />}
                onClick={() => document.getElementById("location")?.scrollIntoView({ behavior: "smooth" })}
                title={t("hotels.showOnMap")}
              >
                {address}
              </Button>
            ) : (
              <Text>{address}</Text>
            )}
          </HStack>
        </Box>
        <Button
          size="lg"
          colorScheme="accent"
          onClick={() => document.getElementById("rooms")?.scrollIntoView({ behavior: "smooth" })}
          flexShrink={0}
        >
          {t("hotels.seeAvailable")}
        </Button>
      </Flex>

      <Grid templateColumns={{ base: "minmax(0, 1fr)", xl: "repeat(2, minmax(0, 1fr))" }} gap={8} mb={10}>
        <PhotoGallery images={images} alt={name} onOpen={handleImageClick} />
        <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 6, md: 8 }}>
          <VStack align="start" spacing={5}>
            <HStack spacing={3}>
              <Flex
                px={3}
                py={2}
                borderRadius="lg"
                bg={userScore > 0 ? "brand.600" : "gray.100"}
                color={userScore > 0 ? "white" : "gray.500"}
                fontWeight="bold"
                fontSize="lg"
              >
                {userScore > 0 ? userScore.toFixed(1) : "—"}
              </Flex>
              <Box>
                <Text fontWeight="semibold">{userScore > 0 ? t("hotels.guestScore") : t("hotels.noReviews")}</Text>
                <Text fontSize="sm" color="gray.500">
                  {t("hotels.reviews", { count: hotel.comments?.length ?? 0 })}
                </Text>
              </Box>
            </HStack>
            <Box>
              <Heading size="sm" mb={2}>{t("hotels.about")}</Heading>
              <Text color="gray.600" whiteSpace="pre-line">{texts.description}</Text>
              <TranslationNote texts={texts} mt={2} />
            </Box>
            <HotelFacilities services={hotel.services} />
          </VStack>
        </Box>
      </Grid>

      <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 2fr) minmax(0, 1fr)" }} gap={8} mt={6}>
        <Box id="rooms" scrollMarginTop="80px">
          <RoomsSection
            loading={roomsLoading}
            hotelId={hotel.id}
            filter={filter}
            setFilter={setFilter} 
            onApplyFilters={handleFilterApply} 
            rooms={rooms} 
            hotelName={name} 
            checkIn={redirectCheckIn} 
            checkOut={redirectCheckOut} 
          />
          </Box>
        <VStack align="stretch" spacing={6} minW={0}>
          {hasMap && (
            <Box id="location" scrollMarginTop="80px">
              <Heading size="md" mb={3}>{t("hotels.location")}</Heading>
              <HotelMap latitude={hotel.latitude} longitude={hotel.longitude} name={name} address={address} />
            </Box>
          )}
          <CommentSection
            property={hotel}
            hasRatedComments={hasRatedComments}
            currentUserId={currentUserId}
            onAddComment={addComment}
            propertyType={1}
          />
        </VStack>
      </Grid>
      <Lightbox open={isLightboxOpen} close={() => setIsLightboxOpen(false)} slides={slides} index={photoIndex} />
    </Box>
  );
}

export default HotelDetails;